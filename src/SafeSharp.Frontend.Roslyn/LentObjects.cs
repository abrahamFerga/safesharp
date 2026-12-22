using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What an expression that a method returns does with the object or array, see ADR-0017.</summary>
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

/// <summary>Methods that lend an object instead of giving it away, and variables with such objects, see ADR-0017.</summary>
internal sealed partial class MethodEffects
{
    private readonly HashSet<ISymbol> _lending = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _lendingShared = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _lentLocals = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, IOperation> _initializers = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, IOperation> _bindings = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _walkers = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// Whether a method, or the get accessor of a property or indexer, lends the object or array that it returns instead
    /// of giving it away. C# writes both in the same way, so the returned expressions decide.
    /// </summary>
    public bool Lends(IMethodSymbol method)
    {
        var (effects, found) = Find(method);
        return effects._lending.Contains(found);
    }

    /// <summary>Whether a method only has shared access to what it lends, because of <c>in</c> or <c>ref readonly</c>.</summary>
    public bool LendsOnlyShared(IMethodSymbol method)
    {
        var (effects, found) = Find(method);
        return effects._lendingShared.Contains(found);
    }

    /// <summary>Whether the result of an expression is an object that a method lends, and not an owner.</summary>
    public bool IsLending(IOperation operation) => operation switch
    {
        IInvocationOperation { TargetMethod: var method } => method.RefKind == RefKind.None && Lends(method),
        IPropertyReferenceOperation { Property.GetMethod: { } getter } reference => getter.RefKind == RefKind.None && Lends(getter) && !IsAssigned(reference),
        _ => false,
    };

    /// <summary>
    /// Whether a variable is declared with an object that something else owns. It borrows the object, and can only move on
    /// to a part of it.
    /// </summary>
    public bool IsLentLocal(ILocalSymbol local) =>
        _lentLocals.Contains(local) || (StandardLibrary.Contains(local) && StandardLibrary.Instance.Effects._lentLocals.Contains(local));

    /// <summary>Whether a variable with a lent object borrows it from an array of objects, see ADR-0018.</summary>
    public bool BorrowsFromArray(ILocalSymbol local) => Initializer(local) is { } value
        && (SubsetTypes.IsInObjectArray(value) || (value.Type is IArrayTypeSymbol { ElementType: var element } && SubsetTypes.IsObjectElement(element)));

    /// <summary>
    /// Whether a <c>ref</c> variable only walks to the object that its method lends: the method returns it or a part of it,
    /// and otherwise only compares it with null, reads values through it and moves it on to a part of what it refers to.
    /// It then borrows in the way in which the version of the method lends, see ADR-0017. Rust would have one method with
    /// <c>&amp;</c> and one with <c>&amp;mut</c>.
    /// </summary>
    public bool IsWalker(ILocalSymbol local) =>
        _walkers.Contains(local) || (StandardLibrary.Contains(local) && StandardLibrary.Instance.Effects._walkers.Contains(local));

    /// <summary>What a returned expression does with the object, according to what is known so far.</summary>
    public Handover Classify(IOperation value)
    {
        value = WithoutConversions(value);
        if (NullTest.IsNull(value) || value is IDefaultValueOperation)
        {
            return Handover.Null;
        }

        return value switch
        {
            IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type.TypeKind: TypeKind.Class } => Handover.Lends,
            ILocalReferenceOperation { Local.RefKind: RefKind.RefReadOnly } => Handover.LendsShared,
            // A ref variable only moves on to parts of what it was bound to, so that decides. An 'in' parameter only shares.
            ILocalReferenceOperation { Local: { RefKind: not RefKind.None } local } =>
                Binding(local) is { } bound && Classify(bound) == Handover.LendsShared ? Handover.LendsShared : Handover.Lends,
            ILocalReferenceOperation { Local: var local } when IsLentLocal(local) && Initializer(local) is { } initializer => Classify(initializer),
            IParameterReferenceOperation { Parameter.RefKind: RefKind.In or RefKind.RefReadOnlyParameter } => Handover.LendsShared,
            IParameterReferenceOperation { Parameter.RefKind: not RefKind.None } => Handover.Lends,
            IFieldReferenceOperation { Instance: { } container } => Behind(container),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when SubsetTypes.BackingField(property.OriginalDefinition) is not null => Behind(container),
            IArrayElementReferenceOperation { ArrayReference: var array } => Behind(array),
            IInvocationOperation { TargetMethod: var method } invocation when IsLending(invocation) => LentBy(method, invocation.Instance),
            IPropertyReferenceOperation { Property.GetMethod: { } getter } reference when IsLending(reference) => LentBy(getter, reference.Instance),
            IConditionalOperation { WhenFalse: { } whenFalse } conditional => Combine(Classify(conditional.WhenTrue), Classify(whenFalse)),
            ICoalesceOperation coalesce => Combine(Classify(coalesce.Value), Classify(coalesce.WhenNull)),
            _ => Handover.Gives,
        };

        // A part of something that the method owns is given away with it.
        Handover Behind(IOperation container) => Classify(container) is Handover.Null ? Handover.Gives : Classify(container);

        Handover LentBy(IMethodSymbol method, IOperation? receiver) =>
            LendsOnlyShared(method) || (receiver is not null && Classify(receiver) == Handover.LendsShared) ? Handover.LendsShared : Handover.Lends;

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
    /// <param name="method">The method that contains the code.</param>
    /// <param name="isExclusive">Which variables with lent objects need exclusive access.</param>
    /// <param name="returnsExclusive">Whether the method lends exclusively what it returns.</param>
    public bool IsChangedThrough(IOperation lent, IMethodSymbol method, Func<ILocalSymbol, bool> isExclusive, bool returnsExclusive)
    {
        var current = lent;
        while (true)
        {
            while (current.Parent is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
            {
                current = current.Parent;
            }

            switch (current.Parent)
            {
                case IFieldReferenceOperation field when field.Instance == current:
                case IArrayElementReferenceOperation element when element.ArrayReference == current:
                case IPropertyReferenceOperation { Property: var property } part
                    when part.Instance == current && SubsetTypes.BackingField(property.OriginalDefinition) is not null:
                    var place = current.Parent;
                    if ((place.Parent is { } user && Changed(user) == place)
                        || (place.Parent is IReturnOperation && method.RefKind == RefKind.Ref)
                        || IsMoved(place, method))
                    {
                        return true;
                    }

                    current = place;
                    continue;

                case IPropertyReferenceOperation { Property: var property } reference when reference.Instance == current:
                    // An increment or a compound assignment calls both accessors.
                    bool isSet = IsAssigned(reference);
                    bool isRead = !isSet || reference.Parent is ICompoundAssignmentOperation or IIncrementOrDecrementOperation;
                    if ((isSet && (property.SetMethod is not { } setter || IsExclusive(setter)))
                        || (isRead && (property.GetMethod is not { } getter || IsExclusive(getter))))
                    {
                        return true;
                    }

                    if (!isSet && property.GetMethod is { } reader && Lends(reader))
                    {
                        current = reference;
                        continue;
                    }

                    return false;

                // A loop over an array of objects that changes an object through its variable, see ADR-0018.
                case IForEachLoopOperation loop when loop.Collection == current:
                    return LoopSource.Of(loop).Variables is [{ } variable] && IsLentLocal(variable) && isExclusive(variable);

                case IInvocationOperation invocation when invocation.Instance == current:
                    if (IsExclusive(invocation.TargetMethod))
                    {
                        return true;
                    }

                    if (Lends(invocation.TargetMethod))
                    {
                        current = invocation;
                        continue;
                    }

                    return false;

                case IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out }:
                    return true;

                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } when IsLentLocal(local):
                    return isExclusive(local);

                // A ref variable that walks to what the method lends borrows in the way in which this version lends.
                case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } when IsWalker(local):
                    return returnsExclusive;

                case ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } assignment
                    when assignment.Value == current && IsLentLocal(local):
                    return isExclusive(local);

                case IReturnOperation:
                    return returnsExclusive;

                default:
                    return false;
            }
        }
    }

    /// <summary>The variables with lent objects through which a method changes something.</summary>
    /// <param name="returnsExclusive">Whether the method lends exclusively what it returns.</param>
    public ImmutableHashSet<ILocalSymbol> ExclusiveLentLocals(MethodBody body, bool returnsExclusive)
    {
        ILocalReferenceOperation[] references = body.Body is null
            ? []
            : [.. body.Body.Descendants().OfType<ILocalReferenceOperation>().Where(r => IsLentLocal(r.Local))];
        var exclusive = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var reference in references)
            {
                if (!exclusive.Contains(reference.Local) && IsChangedThrough(reference, body.Symbol, exclusive.Contains, returnsExclusive))
                {
                    exclusive.Add(reference.Local);
                    isChanged = true;
                }
            }
        }
        while (isChanged);
        return exclusive.ToImmutableHashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
    }

    /// <summary>Whether a method lends or gives an object, which are the only methods that can lend.</summary>
    private static bool CanLend(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Ordinary or MethodKind.PropertyGet, RefKind: RefKind.None } && SubsetTypes.IsOwner(method.ReturnType);

    /// <summary>
    /// The smallest sets that are consistent: a method lends if one of its returned expressions does, and a variable has a
    /// lent object if its initial value is one.
    /// </summary>
    private void FindLending(IReadOnlyCollection<MethodBody> bodies)
    {
        foreach (var declarator in bodies.Where(b => b.Body is not null).SelectMany(b => b.Body!.Descendants().OfType<IVariableDeclaratorOperation>()))
        {
            if (declarator is { Initializer.Value: { } value } && SubsetTypes.IsOwner(declarator.Symbol.Type))
            {
                (declarator.Symbol.RefKind == RefKind.None ? _initializers : _bindings)[declarator.Symbol] = value;
            }
        }

        // The variable of a loop over an array of objects borrows each element in turn, see ADR-0018. The array decides
        // what the loop can lend.
        foreach (var loop in bodies.Where(b => b.Body is not null).SelectMany(b => b.Body!.Descendants().OfType<IForEachLoopOperation>()))
        {
            if (LoopSource.Of(loop) is { Collection: { Type: IArrayTypeSymbol array } collection, Variables: [{ } variable] }
                && SubsetTypes.IsObjectElement(array.ElementType))
            {
                _initializers[variable] = collection;
                _lentLocals.Add(variable);
            }
        }

        var returns = bodies
            .Where(b => b.Body is not null && CanLend(b.Symbol))
            .Select(b => (Method: b.Symbol.OriginalDefinition, Values: b.Body!.Descendants().OfType<IReturnOperation>().Select(r => r.ReturnedValue).OfType<IOperation>().ToArray()))
            .ToArray();
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var (local, value) in _initializers)
            {
                if (!_lentLocals.Contains(local) && IsLentValue(value))
                {
                    isChanged |= _lentLocals.Add(local);
                }
            }

            foreach (var (method, values) in returns.Where(r => !_lending.Contains(r.Method)))
            {
                if (values.Any(v => Classify(v) is Handover.Lends or Handover.LendsShared))
                {
                    isChanged |= _lending.Add(method);
                }
            }
        }
        while (isChanged);

        do
        {
            isChanged = false;
            foreach (var (method, values) in returns.Where(r => _lending.Contains(r.Method) && !_lendingShared.Contains(r.Method)))
            {
                if (values.Any(v => Classify(v) == Handover.LendsShared))
                {
                    isChanged |= _lendingShared.Add(method);
                }
            }
        }
        while (isChanged);
    }

    private void FindWalkers(IReadOnlyCollection<MethodBody> bodies)
    {
        foreach (var body in bodies.Where(b => b.Body is not null && _lending.Contains(b.Symbol.OriginalDefinition)))
        {
            var references = body.Body!.Descendants()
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
        }

        static bool IsReturned(IOperation reference)
        {
            var current = reference;
            while (true)
            {
                var parent = current.Parent;
                switch (parent)
                {
                    case IConversionOperation { IsImplicit: true } or IParenthesizedOperation:
                    case IFieldReferenceOperation field when field.Instance == current:
                        current = parent;
                        continue;
                    case IReturnOperation:
                        return true;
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
                    when part.Instance == current && SubsetTypes.BackingField(property.OriginalDefinition) is not null:
                    current = part;
                    continue;

                // A method or computed property of a struct in the object can change the struct.
                case IInvocationOperation { TargetMethod: var called } invocation when invocation.Instance == current:
                    return current != reference && SubsetTypes.IsCopy(current.Type) && !IsExclusive(called);

                case IPropertyReferenceOperation { Property: var property } computed when computed.Instance == current:
                    return current != reference
                        && SubsetTypes.IsCopy(current.Type)
                        && !IsAssigned(computed)
                        && property.GetMethod is { } getter
                        && !IsExclusive(getter);

                // Moving on: n = ref n.Next.
                case ISimpleAssignmentOperation { IsRef: true, Target: ILocalReferenceOperation { Local: var target } } rebind
                    when SymbolEqualityComparer.Default.Equals(target, local):
                    return rebind.Target == current ? IsPartOf(rebind.Value, local) : current != reference;

                case IReturnOperation:
                    return true;

                case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } comparison
                    when NullTest.IsNull(WithoutConversions(comparison.LeftOperand == current ? comparison.RightOperand : comparison.LeftOperand)):
                    return true;

                case IIsPatternOperation pattern when NullTest.Find(pattern) is { } test && test.Owner == current:
                    return true;

                // A read of a value through the variable.
                default:
                    return current != reference
                        && SubsetTypes.IsCopy(current.Type)
                        && (parent is null || Changed(parent) != current)
                        && parent is not ISimpleAssignmentOperation { IsRef: true };
            }
        }

        static bool IsPartOf(IOperation value, ILocalSymbol local) => WithoutConversions(value) switch
        {
            IFieldReferenceOperation { Instance: { } container } => IsItselfOrPart(container, local),
            IPropertyReferenceOperation { Instance: { } container, Property: var property }
                when SubsetTypes.BackingField(property.OriginalDefinition) is not null => IsItselfOrPart(container, local),
            _ => false,
        };

        static bool IsItselfOrPart(IOperation value, ILocalSymbol local) =>
            WithoutConversions(value) is ILocalReferenceOperation { Local: var variable } && SymbolEqualityComparer.Default.Equals(variable, local)
            || IsPartOf(value, local);
    }

    /// <summary>The initial value of a variable that is declared with a lent object: <c>this</c>, or what a call lends.</summary>
    private bool IsLentValue(IOperation value) => WithoutConversions(value) switch
    {
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type.TypeKind: TypeKind.Class } => true,
        ILocalReferenceOperation { Local: var local } => IsLentLocal(local),
        var other => IsLending(other) || SubsetTypes.IsInObjectArray(other),
    };

    private IOperation? Initializer(ILocalSymbol local) =>
        _initializers.GetValueOrDefault(local) ?? (StandardLibrary.Contains(local) ? StandardLibrary.Instance.Effects._initializers.GetValueOrDefault(local) : null);

    /// <summary>The place to which a ref variable with an object is bound first.</summary>
    private IOperation? Binding(ILocalSymbol local) =>
        _bindings.GetValueOrDefault(local) ?? (StandardLibrary.Contains(local) ? StandardLibrary.Instance.Effects._bindings.GetValueOrDefault(local) : null);

    /// <summary>
    /// Whether the code uses the value of an expression as a lent object: returns it from a method that lends, declares a
    /// variable with it, or lets such a variable move on to it.
    /// </summary>
    private bool IsLentContext(IOperation operation, IMethodSymbol method)
    {
        var context = operation;
        while (context.Parent is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
        {
            context = context.Parent;
        }

        return context.Parent switch
        {
            IReturnOperation => Lends(method),
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var local } } => IsLentLocal(local),
            ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } assignment => assignment.Value == context && IsLentLocal(local),
            _ => false,
        };
    }

    /// <summary>Whether a property or indexer is set, alone or after it is read.</summary>
    private static bool IsAssigned(IOperation place) => place.Parent switch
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

    /// <summary>The effects that belong to a method: those of the library, or those of this program.</summary>
    private (MethodEffects Effects, ISymbol Method) Find(IMethodSymbol method)
    {
        var implementation = StandardLibrary.Contains(method) ? method : PlatformMethods.IsVerified(method) ? null : StandardLibrary.FindMethod(method);
        return implementation is null ? (this, method.OriginalDefinition) : (StandardLibrary.Instance.Effects, implementation.OriginalDefinition);
    }
}
