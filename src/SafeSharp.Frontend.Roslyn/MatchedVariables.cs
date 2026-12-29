using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The variables of patterns that get an object, or a struct with one, out of a union, see ADR-0030, section 8, or the object behind an
/// interface, see ADR-0051. Each lends what is in the union or takes the whole union apart. In C# it is a copy, so it can only lend where no use could tell the difference.
/// </summary>
internal sealed partial class MethodEffects
{
    /// <summary>These variables and the values that their patterns look at.</summary>
    private readonly Dictionary<ILocalSymbol, (IDeclarationPatternOperation Pattern, IOperation Tested)> _matched = new(SymbolEqualityComparer.Default);

    /// <summary>Those that own what they get because of some use, whatever the methods of the program lend.</summary>
    private readonly Dictionary<ILocalSymbol, Taking> _taking = new(SymbolEqualityComparer.Default);

    /// <summary>The operations at each place of the source. Only made for a program with errors.</summary>
    private ILookup<SourceSpan?, IOperation>? _spans;

    /// <summary>Those of which the method returns the value or a part.</summary>
    private readonly Dictionary<ILocalSymbol, IOperation> _returned = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// Whether a method of a struct changes the struct itself, and not only an object in it. Known before all other effects, because they
    /// depend on which patterns take their union apart. A <c>readonly</c> method never does: C# gives what it calls a copy.
    /// </summary>
    private bool _changesStruct;

    /// <summary>Why a variable owns its value.</summary>
    /// <param name="Place">A part of the variable, or the tested union if that is assigned.</param>
    private readonly record struct Taking(IOperation Place, string What);

    /// <summary>Whether a pattern gives a variable an object, or a struct with one.</summary>
    public bool IsMatched(ILocalSymbol local) => _matched.ContainsKey(local);

    /// <summary>The value that a pattern looked at to get the variable of which an expression is a part, or null.</summary>
    public IOperation? TestedFor(IOperation part) => RootOf(part) is ILocalReferenceOperation { Local: var local } && _matched.TryGetValue(local, out var match) ? match.Tested : null;

    /// <summary>What to add to a message about a value that was moved, because a pattern looked at it. Can be empty.</summary>
    /// <param name="tested">The value that the pattern looks at.</param>
    public string ReasonToTake(IOperation tested, Func<IOperation, SourceSpan?> spanOf)
    {
        foreach (var (local, (pattern, _)) in _matched.Where(m => m.Value.Tested == tested && !IsLentLocal(m.Key)).OrderBy(m => m.Value.Pattern.Syntax.SpanStart))
        {
            Taking? reason = _taking.TryGetValue(local, out var taking) ? taking
                : _returned.TryGetValue(local, out var returned) ? new Taking(returned, "is given away")
                : null;
            if (reason is var (place, what))
            {
                return $"; the pattern '{pattern.Syntax}' takes the value out of '{tested.Syntax}', because '{place.Syntax}' {what} at line {spanOf(place)?.StartLine}"
                    + (what == Assigned ? $" while '{local.Name}' is still used" : "");
            }
        }

        return "";
    }

    /// <summary>
    /// The message of the analysis about a value that was moved, with what only the source tells: that <c>Unwrap</c> takes the whole result,
    /// or which use made a pattern move it, or how a method or a variable could borrow it instead.
    /// </summary>
    public string Explain(string code, string message, SourceSpan movedAt, Func<IOperation, SourceSpan?> spanOf)
    {
        _spans ??= _operations.ToLookup(spanOf);
        IOperation[] at = [.. _spans[movedAt]];
        if (at.FirstOrDefault(o => o is not IConversionOperation && (SubsetTypes.IsUnion(o.Type) || SubsetTypes.IsInterfaceOfObject(o.Type))) is { } moved)
        {
            message += moved.Parent is IInvocationOperation call && IsTaken(call, moved) ? StandardLibrary.ReasonToTake(call.TargetMethod) : ReasonToTake(moved, spanOf);
        }

        if (at.FirstOrDefault(o => TakerOf(o) is not null) is { } passed)
        {
            return message + (code == DiagnosticCodes.MoveOutOfBorrow ? $"; {LendingInstead(passed)}" : $"; to keep it, let the method take it with 'in' or 'ref'{InsteadOfProperty(passed)}");
        }

        return code == DiagnosticCodes.MoveOutOfBorrow && at.OfType<IFieldReferenceOperation>().FirstOrDefault() is { } field ? message + ReferenceInstead(field) : message;
    }

    /// <summary>The method of the program that takes a value as an argument, or null. Only its author can let it borrow instead.</summary>
    /// <remarks>Not if the value is converted for it, such as to a union, because C# has no reference to a converted value.</remarks>
    private static IMethodSymbol? TakerOf(IOperation value) =>
        value is not IConversionOperation && value.Parent is IArgumentOperation { Parameter.RefKind: RefKind.None, Parent: IInvocationOperation { TargetMethod: { MethodKind: MethodKind.Ordinary } method } }
            && SubsetTypes.IsDeclaredHere(method)
                ? method
                : null;

    /// <summary>How a method of the program can borrow what it takes now, or null if no such method takes it.</summary>
    public static string? LendingInstead(IOperation value) => TakerOf(value) is not { } method ? null
        : $"if '{method.Name}' only reads it, let it take it with 'in'" + value switch
        {
            // C# allows no reference to a value of a property or method. A variable can only have it if it is lent.
            _ when InsteadOfProperty(value) is { Length: > 0 } field => field,
            IPropertyReferenceOperation { Property.RefKind: RefKind.None } or IInvocationOperation { TargetMethod.RefKind: RefKind.None } => ", and put it into a variable to pass it",
            _ => "",
        };

    /// <summary>What else has to change to pass a reference to a place that is an automatic property, or inside a struct in one. Can be empty.</summary>
    private static string InsteadOfProperty(IOperation place) => place switch
    {
        IPropertyReferenceOperation { Property: { RefKind: RefKind.None } property } when SubsetTypes.BackingField(property.OriginalDefinition) is not null =>
            $" and make '{property.Name}' a field, because C# has no 'in' for a property",
        IFieldReferenceOperation { Instance: { Type.IsValueType: true } container } => InsteadOfProperty(container),
        _ => "",
    };

    /// <summary>
    /// How a variable can refer to a field instead of taking its object, if nothing but walking on assigns the variable. Can be empty. C#
    /// allows no reference to a property, and the analysis of MIR does not know which fields belong to one.
    /// </summary>
    private string ReferenceInstead(IFieldReferenceOperation field)
    {
        if (field.Parent is not IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: { RefKind: RefKind.None } local } }
            || !SubsetTypes.IsNullableOwner(field.Field.Type)
            || !CanBeReferredTo(field))
        {
            return "";
        }

        IOperation[] assigned =
        [
            .. _operations.OfType<ISimpleAssignmentOperation>()
                .Where(a => a.Target is ILocalReferenceOperation target && SymbolEqualityComparer.Default.Equals(target.Local, local))
                .Select(a => a.Value),
        ];
        if (!assigned.All(v => v is IFieldReferenceOperation && CanBeReferredTo(v) && RootOf(v) is ILocalReferenceOperation root && SymbolEqualityComparer.Default.Equals(root.Local, local)))
        {
            return "";
        }

        if (Sequences.IsIterator(_method))
        {
            return "; an iterator cannot keep a reference over a 'yield return', so let a method without 'yield' go through the objects, and fill a 'ref List<T>' with their values";
        }

        string type = field.Field.Type.ToMinimalDisplayString(
            field.SemanticModel!,
            field.Syntax.SpanStart,
            SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        return $"; to only read the object, let the variable refer to it: 'ref readonly {type} {local.Name} = ref {field.Syntax};'"
            + (assigned is [var next, ..] ? $", and later '{local.Name} = ref {next.Syntax};'" : "");

        static bool CanBeReferredTo(IOperation place) => place switch
        {
            IFieldReferenceOperation { Instance: { Type.IsValueType: true } container } => CanBeReferredTo(container),
            IFieldReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation => true,
            _ => false,
        };
    }

    private const string Assigned = "is assigned";

    /// <summary>The variables in the patterns that look at a value.</summary>
    private IEnumerable<ILocalSymbol> VariablesOf(IOperation tested) => _matched.Where(m => m.Value.Tested == tested).Select(m => m.Key);

    private static bool IsPattern(IOperation? operation) => operation is IIsPatternOperation or ISwitchOperation or ISwitchExpressionOperation;

    /// <summary>Finds the smallest set: a method that changes a part of its struct, or calls a method on one that does.</summary>
    private static void FindChangedStructs(IReadOnlyCollection<MethodEffects> methods)
    {
        foreach (var method in methods)
        {
            // Nobody knows what an implementation does with its struct, except that a pure one changes nothing.
            method._changesStruct = LacksPure(method._method);
        }

        MethodEffects[] ofStructs = [.. methods.Where(m => m._method is { IsStatic: false, IsReadOnly: false, ContainingType.IsValueType: true })];
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var method in ofStructs.Where(m => !m._changesStruct && m._operations.Any(m.ChangesStruct)))
            {
                method._changesStruct = isChanged = true;
            }
        }
        while (isChanged);
    }

    private bool ChangesStruct(IOperation operation) =>
        (IsBorrowedForChanges(operation) is { } changed && IsInStruct(changed))
        || (IsMoved(operation) && !IsReturn(operation.Parent) && IsInStruct(operation))
        || Called(operation).Any(c => c.Receiver is { } receiver && IsInStruct(receiver) && ChangesStruct(c.Callee));

    private bool ChangesStruct(IMethodSymbol callee) => Find(callee) is { _changesStruct: true };

    /// <summary>Also the place that a reference which allows changes moves on to.</summary>
    private IOperation? IsBorrowedForChanges(IOperation operation) =>
        operation is ISimpleAssignmentOperation { IsRef: true, Target: ILocalReferenceOperation { Local.RefKind: RefKind.Ref } } rebind ? rebind.Value
        : operation is IReturnOperation { ReturnedValue: { } returned } && _method.RefKind == RefKind.Ref && IsReturn(operation) ? returned
        : Deconstruction.IsTarget(operation) ? operation
        : Changed(operation);

    /// <summary>
    /// Whether a place is <c>this</c> of a struct or a part of it that is in no object. Outside of a constructor, which has a new struct,
    /// C# changes only a copy of a <c>readonly</c> field and of a property without a setter.
    /// </summary>
    private bool IsInStruct(IOperation place) => place switch
    {
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type.IsValueType: true } => true,
        IFieldReferenceOperation { Field.IsReadOnly: false, Instance: { Type.IsValueType: true } container } => IsInStruct(container),
        IPropertyReferenceOperation { Property.SetMethod: not null, Instance: { Type.IsValueType: true } container } when IsPlaceOfField(place) => IsInStruct(container),
        IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: var operand } => IsInStruct(operand),
        _ => false,
    };

    private bool IsPlaceOfField(IOperation part) => part is IFieldReferenceOperation
        || part is IPropertyReferenceOperation { Property: var property } && FieldOf(property) is not null;

    /// <summary>Finds the variables, and what the uses of each say about it.</summary>
    private void FindMatched()
    {
        foreach (var pattern in _operations.OfType<IDeclarationPatternOperation>())
        {
            if (pattern.DeclaredSymbol is ILocalSymbol local && IsMoved(local.Type) && TestedBy(pattern) is { } tested && (SubsetTypes.IsUnion(tested.Type) || SubsetTypes.IsInterfaceOfObject(tested.Type)))
            {
                _matched.Add(local, (pattern, tested));
            }
        }

        if (_matched.Count == 0)
        {
            return;
        }

        foreach (var use in _operations.OfType<ILocalReferenceOperation>().Where(u => IsMatched(u.Local)).OrderBy(u => u.Syntax.SpanStart))
        {
            var (taking, returned) = Follow(use);
            if ((taking ?? FindReplacement(use, _matched[use.Local].Pattern, _matched[use.Local].Tested)) is { } reason)
            {
                _taking.TryAdd(use.Local, reason);
            }

            if (returned is not null)
            {
                _returned.TryAdd(use.Local, returned);
            }
        }

        // What takes a part of an object, or returns it, does the same with the variable that has this object: Node n and n.Union is Node m.
        bool isChanged;
        do
        {
            isChanged = false;
            foreach (var (inner, (_, tested)) in _matched)
            {
                if (RootOf(tested) is ILocalReferenceOperation { Local: var outer } && IsMatched(outer))
                {
                    isChanged |= _taking.ContainsKey(inner) && _taking.TryAdd(outer, new Taking(tested, "is given away"));
                    isChanged |= _returned.TryGetValue(inner, out var returned) && _returned.TryAdd(outer, returned);
                }
            }
        }
        while (isChanged);

        static IOperation? TestedBy(IOperation pattern)
        {
            var current = pattern;
            while (current is not null && !IsPattern(current))
            {
                current = current.Parent;
            }

            return current switch
            {
                IIsPatternOperation @is => @is.Value,
                ISwitchOperation @switch => @switch.Value,
                ISwitchExpressionOperation @switch => @switch.Value,
                _ => null,
            };
        }
    }

    private IOperation RootOf(IOperation place)
    {
        while (IsPlaceOfField(place) && place.ChildOperations.FirstOrDefault() is { } container)
        {
            place = container;
        }

        return place;
    }

    /// <summary>
    /// Whether a use of a variable gives a part of it away, or changes the variable itself and not only an object in it. Otherwise, the part
    /// that the method returns, if any: then the owner of the union decides.
    /// </summary>
    private (Taking? Taking, IOperation? Returned) Follow(ILocalReferenceOperation use)
    {
        IOperation current = use;
        bool isStored = true; // In the variable itself, and not in an object.
        while (true)
        {
            var value = current;
            while (value.Parent is IConversionOperation { IsImplicit: true, OperatorMethod: null } or IParenthesizedOperation)
            {
                value = value.Parent;
            }

            var user = value.Parent!;
            if (IsPattern(user))
            {
                return default; // See above, in FindMatched.
            }

            if (IsMoved(current))
            {
                return IsReturn(user) || (IsOwner(current.Type) && IsReturnedBy(user)) ? (null, current) : (new Taking(current, "is given away"), null);
            }

            if (isStored && (IsBorrowedForChanges(user) == value || Deconstruction.IsTarget(value)))
            {
                return (new Taking(use, "is changed"), null);
            }

            bool isInStruct = isStored && current.Type!.IsValueType;
            switch (user)
            {
                case IFieldReferenceOperation or IPropertyReferenceOperation when IsPlaceOfField(user) && user.ChildOperations.First() == value:
                    isStored = isInStruct && user is not (IFieldReferenceOperation { Field.IsReadOnly: true } or IPropertyReferenceOperation { Property.SetMethod: null });
                    current = user;
                    continue;

                case IInvocationOperation { TargetMethod: var called } invocation when invocation.Instance == value:
                    return isInStruct && ChangesStruct(called) ? (new Taking(use, "is changed"), null) : default;

                case IPropertyReferenceOperation { Property: var property } computed when computed.Instance == value:
                    return isInStruct
                        && ((property.GetMethod is { } getter && ChangesStruct(getter))
                            || (IsAssigned(computed) && property.SetMethod is { } setter && ChangesStruct(setter)))
                                ? (new Taking(use, "is changed"), null)
                                : default;

                default:
                    return default;
            }
        }
    }

    /// <summary>Also where <c>c ? a : b</c> is returned, so that the message about an object there is the same as without a pattern.</summary>
    private static bool IsReturnedBy(IOperation user)
    {
        while (user is IConditionalOperation or IConversionOperation { OperatorMethod: null } or IParenthesizedOperation && user.Parent is { } parent)
        {
            user = parent;
        }

        return IsReturn(user);
    }

    /// <summary>
    /// The assignment that gives the tested place another union between the pattern and a use of its variable, in the order of the source.
    /// C# still has its copy then.
    /// </summary>
    private Taking? FindReplacement(ILocalReferenceOperation use, IDeclarationPatternOperation pattern, IOperation tested) => _operations.OfType<ISimpleAssignmentOperation>()
        .Where(a => !a.IsRef && a.Syntax.SpanStart > pattern.Syntax.SpanStart && a.Syntax.Span.End <= use.Syntax.SpanStart && AreSamePlace(a.Target, tested))
        .Select(a => (Taking?)new Taking(a.Target, Assigned))
        .FirstOrDefault();

    private bool AreSamePlace(IOperation? a, IOperation? b) => (a, b) switch
    {
        (ILocalReferenceOperation x, ILocalReferenceOperation y) => SymbolEqualityComparer.Default.Equals(x.Local, y.Local),
        (IParameterReferenceOperation x, IParameterReferenceOperation y) => SymbolEqualityComparer.Default.Equals(x.Parameter, y.Parameter),
        (IInstanceReferenceOperation x, IInstanceReferenceOperation y) => x.ReferenceKind == y.ReferenceKind,
        (IFieldReferenceOperation x, IFieldReferenceOperation y) => SymbolEqualityComparer.Default.Equals(x.Field, y.Field) && AreSamePlace(x.Instance, y.Instance),
        (IPropertyReferenceOperation x, IPropertyReferenceOperation y) =>
            IsPlaceOfField(x) && SymbolEqualityComparer.Default.Equals(x.Property, y.Property) && AreSamePlace(x.Instance, y.Instance),
        _ => false,
    };

    /// <summary>Whether a variable lends, according to what is known so far. More methods that lend never make this false again.</summary>
    private bool IsLentMatch(ILocalSymbol local, IOperation tested) =>
        !_taking.ContainsKey(local) && !IsNew(tested) && (!_returned.ContainsKey(local) || Classify(tested) is not Handover.Gives);

    /// <summary>Whether a value has no name, so that nothing can use it after the pattern.</summary>
    private bool IsNew(IOperation value) => WithoutConversions(value) switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation => false,
        IInvocationOperation { TargetMethod.RefKind: not RefKind.None } or IPropertyReferenceOperation { Property.RefKind: not RefKind.None } => false,
        var lent when IsLending(lent) => false,
        IFieldReferenceOperation { Instance: { } container } => IsNew(container),
        IPropertyReferenceOperation { Instance: { } container } part when IsPlaceOfField(part) => IsNew(container),
        IArrayElementReferenceOperation { ArrayReference: var array } => IsNew(array),
        _ => true,
    };
}
