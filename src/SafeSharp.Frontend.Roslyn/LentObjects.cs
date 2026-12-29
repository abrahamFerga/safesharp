using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What an expression that a method returns does with the object or array, see ADR-0025.</summary>
internal enum Handover
{
    /// <summary><c>null</c>, which fits both.</summary>
    Null,

    /// <summary>The caller gets the object and becomes its owner.</summary>
    Gives,

    /// <summary>The object keeps its owner, and the caller can change it.</summary>
    Lends,

    /// <summary>The object keeps its owner, and the method only has shared access to it.</summary>
    LendsShared,
}

/// <summary>Methods that lend an object instead of giving it away, and variables with such objects, see ADR-0025.</summary>
internal sealed partial class MethodEffects
{
    private readonly HashSet<ISymbol> _lentLocals = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, IOperation> _initializers = new(SymbolEqualityComparer.Default);

    /// <summary>The places to which ref variables with an object are bound first.</summary>
    private readonly Dictionary<ISymbol, IOperation> _bindings = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _walkers = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// Whether the method, or the get accessor of a property or indexer, lends the object or array that it returns instead
    /// of giving it away. C# writes both in the same way, so the returned expressions decide.
    /// </summary>
    public bool Lends { get; private set; }

    /// <summary>Whether the method only has shared access to what it lends, because of <c>in</c> or <c>ref readonly</c>.</summary>
    public bool LendsOnlyShared { get; private set; }

    /// <summary>
    /// Whether the method lends exclusively, if the caller asks for it. A method that changes its object always does, and one
    /// that only has shared access never does.
    /// </summary>
    public bool LendsExclusively(bool isAsked) => Lends && !LendsOnlyShared && (isAsked || IsExclusive);

    /// <summary>Whether the result of an expression is an object that a method lends, and not an owner.</summary>
    public bool IsLending(IOperation operation) => operation switch
    {
        IInvocationOperation { TargetMethod: var method } => method.RefKind == RefKind.None && Find(method) is { Lends: true },
        _ when PropertyUse.Of(operation) is { Property: { GetMethod: { RefKind: RefKind.None } getter } property } =>
            ContentField(property) is null && Find(getter) is { Lends: true } && !IsAssigned(operation),
        _ => false,
    };

    /// <summary>
    /// Whether a variable is declared with an object that something else owns. It borrows the object, and can only move on
    /// to a part of it. Also whether the variable of a pattern refers to what is in a union, which can be a struct.
    /// </summary>
    public bool IsLentLocal(ILocalSymbol local) => _lentLocals.Contains(local);

    /// <summary>Whether a variable with a lent object borrows it from an array of objects, see ADR-0026.</summary>
    public bool BorrowsFromArray(ILocalSymbol local) => SourceOf(local) is { } value
        && (IsInObjectArray(value) || (value.Type is IArrayTypeSymbol { ElementType: var element } && IsObjectElement(element)));

    /// <summary>
    /// The collection of the library that a lent object belongs to, or null. This is not the case for an object that another
    /// method lends, although it can come from a collection.
    /// </summary>
    /// <param name="lent">A call or property that lends, or a variable with a lent object.</param>
    public ITypeSymbol? CollectionOf(IOperation lent)
    {
        var owner = WithoutConversions(lent) switch
        {
            ILocalReferenceOperation { Local: var local } when SourceOf(local) is { } value =>
                StandardLibrary.FindClass(value.Type) is not null && !IsLentValue(value) ? value.Type : CollectionOf(value),
            IInvocationOperation { TargetMethod: var method } => method.ContainingType,
            var use => PropertyUse.Of(use)?.Property.ContainingType,
        };
        return StandardLibrary.FindClass(owner) is null ? null : owner;
    }

    /// <summary>
    /// Whether a <c>ref</c> variable only walks to the object that its method lends: the method returns it or a part of it,
    /// and otherwise only compares it with null, reads values through it and moves it on to a part of what it refers to.
    /// It then borrows in the way in which the version of the method lends, see ADR-0025. Rust would have one method with
    /// <c>&amp;</c> and one with <c>&amp;mut</c>.
    /// </summary>
    public bool IsWalker(ILocalSymbol local) => _walkers.Contains(local);

    /// <summary>What a variable with a lent object gets first, or the union that has it.</summary>
    private IOperation? SourceOf(ILocalSymbol local) =>
        _matched.TryGetValue(local, out var matched) ? matched.Tested : _initializers.GetValueOrDefault(local);

    /// <summary>What a returned expression does with the object, according to what is known so far.</summary>
    public Handover Classify(IOperation value)
    {
        value = WithoutConversions(value);
        if (NullTest.IsNull(value) || value is IDefaultValueOperation or IThrowOperation)
        {
            return Handover.Null;
        }

        return value switch
        {
            _ when SubsetTypes.IsThis(value) && (SubsetTypes.IsOwner(value.Type) || SubsetTypes.IsSharedObject(value.Type)) =>
                SubsetTypes.IsSharedObject(value.Type) ? Handover.LendsShared : Handover.Lends, // Others can have the same object, see ADR-0054.

            // Only the struct as a whole cannot be lent, because no method lends a struct.
            IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type: var type } when IsMovedStruct(type) => Handover.Lends,
            ILocalReferenceOperation { Local.RefKind: RefKind.RefReadOnly } => Handover.LendsShared,
            // A ref variable only moves on to parts of what it was bound to, so that decides. An 'in' parameter only shares.
            ILocalReferenceOperation { Local: { RefKind: not RefKind.None } local } =>
                _bindings.GetValueOrDefault(local) is { } bound && Classify(bound) == Handover.LendsShared ? Handover.LendsShared : Handover.Lends,
            ILocalReferenceOperation { Local: var local } when IsLentLocal(local) && SourceOf(local) is { } source => Classify(source),
            IParameterReferenceOperation { Parameter.RefKind: RefKind.In or RefKind.RefReadOnlyParameter } => Handover.LendsShared,
            IParameterReferenceOperation { Parameter: var parameter } when Comparisons.IsLent(parameter) => Handover.LendsShared,
            IParameterReferenceOperation { Parameter.RefKind: not RefKind.None } => Handover.Lends,
            _ when CapturedParameters.IsUse(value) => Handover.Lends,
            IFieldReferenceOperation { Instance: { } container } => Behind(container),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when FieldOf(property) is not null => Behind(container),
            IArrayElementReferenceOperation { ArrayReference: var array } => Behind(array),
            IInvocationOperation { TargetMethod: var method } invocation when IsLending(invocation) => LentBy(method, SubsetTypes.ReceiverOf(invocation)),
            _ when PropertyUse.Of(value) is { Property.GetMethod: { } getter, Instance: var lender } && IsLending(value) => LentBy(getter, lender),
            IConditionalAccessInstanceOperation instance => Classify(ConditionalAccess.ObjectOf(instance)),
            IConditionalOperation { WhenFalse: { } whenFalse } conditional => Combine(Classify(conditional.WhenTrue), Classify(whenFalse)),
            ICoalesceOperation coalesce => Combine(Classify(coalesce.Value), Classify(coalesce.WhenNull)),
            _ => Handover.Gives,
        };

        // A part of something that the method owns is given away with it.
        Handover Behind(IOperation container) => Classify(container) is Handover.Null ? Handover.Gives : Classify(container);

        Handover LentBy(IMethodSymbol method, IOperation? receiver) =>
            Find(method) is { LendsOnlyShared: true } || (receiver is not null && Classify(receiver) == Handover.LendsShared) ? Handover.LendsShared : Handover.Lends;

        static Handover Combine(Handover a, Handover b) =>
            a == Handover.LendsShared || b == Handover.LendsShared ? Handover.LendsShared
            : a == Handover.Lends || b == Handover.Lends ? Handover.Lends
            : a == Handover.Null && b == Handover.Null ? Handover.Null
            : Handover.Gives;
    }

    /// <summary>
    /// Whether the code changes a lent object or something reached through it, so that it needs exclusive access: it
    /// writes a part, borrows one with <c>ref</c>, moves one out, calls a method that changes the object, or lends the
    /// object on to code that does one of these.
    /// </summary>
    /// <param name="lent">A call or property that lends, or a variable with a lent object.</param>
    /// <param name="isExclusive">Which variables with lent objects need exclusive access.</param>
    /// <param name="returnsExclusive">Whether the method lends exclusively what it returns.</param>
    public bool IsChangedThrough(IOperation lent, Func<ILocalSymbol, bool> isExclusive, bool returnsExclusive)
    {
        var current = lent;
        while (true)
        {
            var loopOrParent = current.Parent is IConversionOperation { Parent: IForEachLoopOperation around } ? around : current.Parent!;
            if (Sequences.CalledBy(loopOrParent).FirstOrDefault(c => c.Receiver == current).Method is { } start)
            {
                return Changes(start);
            }

            if (SpanTypes.FindLoan(current) is { } isExclusiveLoan)
            {
                return isExclusiveLoan;
            }

            while (LoopOver(current) is null && current.Parent is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
            {
                current = current.Parent;
            }

            if (LoopOver(current) is { } loop)
            {
                // The loop can change an object of the array or collection through its variable, see ADR-0021 and ADR-0026.
                return loop.Variables.Any(v => v is not null && IsLentLocal(v) && isExclusive(v));
            }

            if (DeconstructedBy(current) is { } deconstruct)
            {
                return Changes(deconstruct);
            }

            switch (current.Parent is IArgumentOperation { Parameter: var parameter, Parent: var call } && SubsetTypes.IsReceiver(parameter) ? call! : current.Parent!)
            {
                case IFieldReferenceOperation field when field.Instance == current:
                case IArrayElementReferenceOperation element when element.ArrayReference == current:
                case IPropertyReferenceOperation { Property: var property } part
                    when part.Instance == current && FieldOf(property) is not null:
                    var place = current.Parent!;
                    if ((place.Parent is { } user && Changed(user) == place)
                        || Deconstruction.IsTarget(place)
                        || (IsReturn(place.Parent) && _method.RefKind == RefKind.Ref)
                        || IsMoved(place))
                    {
                        return true;
                    }

                    current = place;
                    continue;

                case { } reference when PropertyUse.Of(reference) is { Property: var property, Instance: var used } && used == current:
                    // An increment or a compound assignment calls both accessors.
                    bool isSet = IsAssigned(reference);
                    bool isRead = !isSet || reference.Parent is ICompoundAssignmentOperation or IIncrementOrDecrementOperation;
                    if ((isSet && (property.SetMethod is not { } setter || Changes(setter)))
                        || (isRead && (property.GetMethod is not { } getter || Changes(getter))))
                    {
                        return true;
                    }

                    if (!isSet && property.GetMethod is { } reader && Find(reader) is { Lends: true })
                    {
                        current = reference;
                        continue;
                    }

                    return false;


                case IInvocationOperation invocation when SubsetTypes.ReceiverOf(invocation) == current:
                    if (Changes(invocation.TargetMethod))
                    {
                        return true;
                    }

                    if (Find(invocation.TargetMethod) is { Lends: true })
                    {
                        current = invocation;
                        continue;
                    }

                    return false;

                case IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out }:
                case IArgumentOperation argument when LendingMember.KindOf(argument) == RefKind.Ref:
                    return true;

                case IConditionalAccessOperation access when access.Operation == current:
                    current = ConditionalAccess.InstanceOf(access);
                    continue;

                // The variables of the patterns refer to parts of the union.
                case var pattern when IsPattern(pattern):
                    return VariablesOf(current).Any(v => IsLentLocal(v) && isExclusive(v));

                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } when IsLentLocal(local):
                    return isExclusive(local);

                // A ref variable that walks to what the method lends borrows in the way in which this version lends.
                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } when IsWalker(local):
                    return returnsExclusive;

                case ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } assignment
                    when assignment.Value == current && IsLentLocal(local):
                    return isExclusive(local);

                case IReturnOperation:
                    return returnsExclusive && IsReturn(current.Parent);

                // A delegate for a method of the object, which it borrows as a call does.
                case IMethodReferenceOperation reference when reference.Instance == current:
                    return Changes(reference.Method);

                default:
                    return false;
            }
        }
    }

    /// <summary>The loop that goes through an array or collection, also through the keys or values of a dictionary.</summary>
    private static LoopSource? LoopOver(IOperation collection) =>
        (collection.Parent is IPropertyReferenceOperation or IConversionOperation ? collection.Parent.Parent is IConversionOperation conversion ? conversion.Parent : collection.Parent.Parent : collection.Parent)
            is IForEachLoopOperation loop && LoopSource.Of(loop) is var source && source.Collection == collection
                ? source
                : null;

    /// <summary>The method of the program that a deconstruction calls on a value, or null.</summary>
    private static IMethodSymbol? DeconstructedBy(IOperation value)
    {
        var whole = value;
        while (whole.Parent is ITupleOperation or IConversionOperation or IParenthesizedOperation)
        {
            whole = whole.Parent;
        }

        return whole.Parent is IDeconstructionAssignmentOperation deconstruction && deconstruction.Value == whole
            ? Deconstruction.Of(deconstruction).Evaluated().Select(p => p.Of).FirstOrDefault(p => p.Method is { } method && !SmallTypes.HasParts(method) && WithoutConversions(p.Value!) == value)?.Method
            : null;
    }

    /// <summary>Whether a method changes the object that it is called on.</summary>
    private bool Changes(IMethodSymbol callee) => Find(callee) is { IsExclusive: true };

    /// <summary>The variables with lent objects through which the method changes something.</summary>
    /// <param name="returnsExclusive">Whether the method lends exclusively what it returns.</param>
    public ImmutableHashSet<ILocalSymbol> ExclusiveLentLocals(bool returnsExclusive)
    {
        ILocalReferenceOperation[] references = [.. _operations.OfType<ILocalReferenceOperation>().Where(r => IsLentLocal(r.Local))];
        var exclusive = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var reference in references)
            {
                if (!exclusive.Contains(reference.Local) && IsChangedThrough(reference, exclusive.Contains, returnsExclusive))
                {
                    exclusive.Add(reference.Local);
                    isChanged = true;
                }
            }
        }
        while (isChanged);
        return exclusive.ToImmutableHashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
    }

    /// <summary>
    /// The smallest sets that are consistent: a method lends if one of its returned expressions does, and a variable has a
    /// lent object if its initial value is one.
    /// </summary>
    private static void FindLending(IReadOnlyCollection<MethodEffects> methods)
    {
        foreach (var method in methods)
        {
            method.FindInitialValues();
        }

        FindChangedStructs(methods);
        foreach (var method in methods)
        {
            method.FindMatched();
        }

        var returns = methods.Where(m => m.CanLend).Select(m => (Method: m, Values: m.ReturnedValues())).ToArray();
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var method in methods)
            {
                foreach (var (local, value) in method._initializers)
                {
                    isChanged |= !method.IsLentLocal((ILocalSymbol)local) && method.IsLentValue(value) && method._lentLocals.Add(local);
                }

                foreach (var (local, (_, tested)) in method._matched)
                {
                    isChanged |= !method.IsLentLocal(local) && method.IsLentMatch(local, tested) && method._lentLocals.Add(local);
                }
            }

            foreach (var (method, values) in returns.Where(r => !r.Method.Lends))
            {
                method.Lends = values.Any(v => method.Classify(v) is Handover.Lends or Handover.LendsShared);
                isChanged |= method.Lends;
            }
        }
        while (isChanged);

        do
        {
            isChanged = false;
            foreach (var (method, values) in returns.Where(r => r.Method is { Lends: true, LendsOnlyShared: false }))
            {
                method.LendsOnlyShared = values.Any(v => method.Classify(v) == Handover.LendsShared);
                isChanged |= method.LendsOnlyShared;
            }
        }
        while (isChanged);
    }

    /// <summary>Whether the method lends or gives an object, which are the only methods that can lend.</summary>
    private bool CanLend =>
        _method is { MethodKind: MethodKind.Ordinary or MethodKind.LocalFunction or MethodKind.PropertyGet, RefKind: RefKind.None } && IsOwner(_method.ReturnType);

    private IOperation[] ReturnedValues() => [.. _operations.Where(IsReturn).Select(r => ((IReturnOperation)r).ReturnedValue).OfType<IOperation>()];

    private void FindInitialValues()
    {
        foreach (var declarator in _operations.OfType<IVariableDeclaratorOperation>())
        {
            if (declarator is { Initializer.Value: { } value } && IsOwner(declarator.Symbol.Type))
            {
                (declarator.Symbol.RefKind == RefKind.None ? _initializers : _bindings)[declarator.Symbol] = value;
            }
        }

        // The variable of a loop over objects borrows each element in turn, see ADR-0021 and ADR-0026. The array or
        // collection decides what the loop can lend.
        foreach (var loop in _operations.OfType<IForEachLoopOperation>())
        {
            var (collection, variables, members) = LoopSource.Of(loop);
            if (variables is [{ RefKind: RefKind.None } item] && Sequences.ElementOf(collection.Type) is { } lentType && IsOwner(lentType))
            {
                _initializers[item] = collection;
                _lentLocals.Add(item);
            }

            for (int i = 0; i < variables.Length; i++)
            {
                if (variables[i] is { } variable
                    && (members is null ? collection.Type is IArrayTypeSymbol array && IsObjectElement(array.ElementType) : Find(members.ItemsAt[i]) is { Lends: true }))
                {
                    _initializers[variable] = collection;
                    _lentLocals.Add(variable);
                }
            }
        }
    }

    /// <summary>
    /// Finds the variables that only walk, see <see cref="IsWalker"/>. Where generic code lends an object, it returns a copy
    /// of a value. The variable walks there in the same way, or else the code could be valid for objects and not for values.
    /// </summary>
    private void FindWalkers()
    {
        if (!_program.LendsObjects(_method))
        {
            return;
        }

        var references = _operations
            .OfType<ILocalReferenceOperation>()
            .Where(r => r.Local.RefKind == RefKind.Ref && SubsetTypes.IsOwner(r.Local.Type))
            .GroupBy(r => r.Local, SymbolEqualityComparer.Default);
        foreach (var group in references)
        {
            var local = (ILocalSymbol)group.Key!;
            if (group.Any(r => IsReturned(r)) && group.All(r => IsWalkerUse(r, local)))
            {
                _walkers.Add(local);
            }
        }

        bool IsReturned(IOperation reference)
        {
            var current = reference;
            while (true)
            {
                var parent = current.Parent;
                switch (parent)
                {
                    case IConversionOperation { IsImplicit: true } or IParenthesizedOperation:
                    case IFieldReferenceOperation field when field.Instance == current:
                    case IPropertyReferenceOperation { Property: var property } part
                        when part.Instance == current && FieldOf(property) is not null:
                        current = parent;
                        continue;
                    case IReturnOperation:
                        return IsReturn(parent);
                    default:
                        return false;
                }
            }
        }
    }

    /// <summary>Whether a use of a <c>ref</c> variable leaves everything as it is, see <see cref="IsWalker"/>.</summary>
    private bool IsWalkerUse(ILocalReferenceOperation reference, ILocalSymbol local)
    {
        IOperation current = reference;
        while (true)
        {
            var parent = current.Parent;
            switch (parent)
            {
                case IConversionOperation { IsImplicit: true } or IParenthesizedOperation:
                    current = parent;
                    continue;

                case IFieldReferenceOperation field when field.Instance == current:
                    current = field;
                    continue;

                case IPropertyReferenceOperation { Property: var property } part
                    when part.Instance == current && FieldOf(property) is not null:
                    current = part;
                    continue;

                // A method or computed property of a struct in the object can change the struct.
                case IInvocationOperation { TargetMethod: var called } invocation when invocation.Instance == current:
                    return current != reference && IsCopy(current.Type) && !Changes(called);

                case IPropertyReferenceOperation { Property: var property } computed when computed.Instance == current:
                    return current != reference
                        && IsCopy(current.Type)
                        && !IsAssigned(computed)
                        && property.GetMethod is { } getter
                        && !Changes(getter);

                // Moving on: n = ref n.Next.
                case ISimpleAssignmentOperation { IsRef: true, Target: ILocalReferenceOperation { Local: var target } } rebind
                    when SymbolEqualityComparer.Default.Equals(target, local):
                    return rebind.Target == current ? IsPartOf(rebind.Value, local) : current != reference;

                case IReturnOperation:
                    return IsReturn(parent);

                case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } comparison
                    when NullTest.IsNull(WithoutConversions(comparison.LeftOperand == current ? comparison.RightOperand : comparison.LeftOperand)):
                    return true;

                case IIsPatternOperation or ISwitchOperation or ISwitchExpressionOperation when !VariablesOf(current).Any():
                    return true;

                // A read of a value through the variable.
                default:
                    return current != reference
                        && IsCopy(current.Type)
                        && (parent is null || Changed(parent) != current)
                        && !Deconstruction.IsTarget(current)
                        && parent is not ISimpleAssignmentOperation { IsRef: true };
            }
        }

        bool IsPartOf(IOperation value, ILocalSymbol local) => WithoutConversions(value) switch
        {
            IFieldReferenceOperation { Instance: { } container } => IsItselfOrPart(container, local),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when FieldOf(property) is not null => IsItselfOrPart(container, local),
            _ => false,
        };

        bool IsItselfOrPart(IOperation value, ILocalSymbol local) =>
            WithoutConversions(value) is ILocalReferenceOperation { Local: var variable } && SymbolEqualityComparer.Default.Equals(variable, local)
            || IsPartOf(value, local);
    }

    /// <summary>The initial value of a variable that is declared with a lent object: <c>this</c>, or what a call lends.</summary>
    private bool IsLentValue(IOperation value) => WithoutConversions(value) switch
    {
        var self when SubsetTypes.IsThis(self) && SubsetTypes.IsOwner(self.Type) => true,
        ILocalReferenceOperation { Local: var local } => IsLentLocal(local),
        var other => IsLending(other) || IsInObjectArray(other),
    };

    /// <summary>
    /// An element of an array of objects, or a part of the object in one. It stays where it is, so reading it borrows it,
    /// see ADR-0026.
    /// </summary>
    private bool IsInObjectArray(IOperation place) => place switch
    {
        IArrayElementReferenceOperation { ArrayReference.Type: IArrayTypeSymbol array } => IsObjectElement(array.ElementType),
        IFieldReferenceOperation { Instance: { } container } => IsInObjectArray(container),
        IPropertyReferenceOperation { Instance: { } container, Property: var property } =>
            FieldOf(property) is not null && IsInObjectArray(container),
        IConversionOperation { IsImplicit: true, Operand: var operand } => IsInObjectArray(operand),
        IParenthesizedOperation { Operand: var operand } => IsInObjectArray(operand),
        _ => false,
    };

    /// <summary>
    /// Whether the code uses the value of an expression as a lent object: returns it from a method that lends, declares a
    /// variable with it, or lets such a variable move on to it.
    /// </summary>
    private bool IsLentContext(IOperation operation)
    {
        var context = operation;
        while (context.Parent is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
        {
            context = context.Parent;
        }

        return context.Parent switch
        {
            IReturnOperation { Kind: OperationKind.YieldReturn } => true, // Only for one round of the loop, see ADR-0053.
            IReturnOperation => Lends && IsReturn(context.Parent),
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } => IsLentLocal(local),
            ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } assignment => assignment.Value == context && IsLentLocal(local),
            _ => false,
        };
    }

    /// <summary>Whether a property or indexer is set, alone or after it is read.</summary>
    private static bool IsAssigned(IOperation place) => Deconstruction.IsTarget(place) || place.Parent switch
    {
        IAssignmentOperation assignment => assignment.Target == place,
        IIncrementOrDecrementOperation increment => increment.Target == place,
        _ => false,
    };

    private static IOperation WithoutConversions(IOperation value)
    {
        while (true)
        {
            switch (value)
            {
                case IConversionOperation { IsImplicit: true, Operand: var operand }:
                    value = operand;
                    break;
                case IParenthesizedOperation { Operand: var operand }:
                    value = operand;
                    break;
                default:
                    return value;
            }
        }
    }
}
