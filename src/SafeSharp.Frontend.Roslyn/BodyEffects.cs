using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// What the code of one method does, for one <see cref="MethodPattern"/>: which values are owners, what it changes, what it
/// lends, and which of its variables have lent objects.
/// </summary>
internal sealed partial class BodyEffects
{
    private readonly MethodEffects _program;
    private readonly MethodBody _body;
    private readonly Dictionary<ISymbol, bool> _isOwnerParameter = new(SymbolEqualityComparer.Default);

    public BodyEffects(MethodEffects program, MethodBody body, MethodPattern pattern)
    {
        _program = program;
        _body = body;
        Pattern = pattern;
        foreach (var (parameter, isOwner) in pattern.Parameters)
        {
            _isOwnerParameter.Add(parameter, isOwner);
        }

        FindInitializers();
    }

    public MethodPattern Pattern { get; }

    private IMethodSymbol Method => _body.Symbol;

    /// <summary><see cref="SubsetTypes.IsOwner"/> for a type in this code, which can contain its type parameters.</summary>
    public bool IsOwner(ITypeSymbol? type) =>
        type is ITypeParameterSymbol && _isOwnerParameter.TryGetValue(type, out bool isOwner) ? isOwner : SubsetTypes.IsOwner(type);

    /// <inheritdoc cref="IsOwner"/>
    private bool IsCopy(ITypeSymbol? type) => type is ITypeParameterSymbol ? !IsOwner(type) : SubsetTypes.IsCopy(type);

    /// <summary><see cref="SubsetTypes.IsObjectElement"/> for a type in this code. An array of numbers has no owners in it.</summary>
    private bool IsObjectElement(ITypeSymbol type) => SubsetTypes.IsObjectElement(type) && IsOwner(type);

    /// <inheritdoc cref="MethodEffects.IsExclusive"/>
    /// <param name="method">As the code refers to it, or with type arguments.</param>
    public bool IsExclusive(IMethodSymbol method) => _program.IsExclusive(method, IsOwner);

    /// <summary>
    /// Whether an expression can store another object or array in an existing place. Outside of calls, only a whole
    /// statement can. An expression can also move an object out of a place, but ownership analysis reports every later use
    /// of that place.
    /// </summary>
    public bool MayReplaceOwner(IOperation expression) =>
        expression.DescendantsAndSelf().SelectMany(Called).Any(c => _program.ReplacesOwner(c.Callee, IsOwner));

    /// <summary>Every method that the code can call, and more: both accessors of each property.</summary>
    public IEnumerable<IMethodSymbol> Mentioned()
    {
        foreach (var operation in _body.Initializers.Select(i => i.Value).Append(_body.Body).OfType<IOperation>().SelectMany(o => o.DescendantsAndSelf()))
        {
            IMethodSymbol?[] methods = operation switch
            {
                IInvocationOperation invocation => [invocation.TargetMethod],
                IObjectCreationOperation creation => [creation.Constructor],
                IBinaryOperation binary => [binary.OperatorMethod],
                IUnaryOperation unary => [unary.OperatorMethod],
                ICompoundAssignmentOperation assignment => [assignment.OperatorMethod],
                IPropertyReferenceOperation { Property: var property } => [property.GetMethod, property.SetMethod],
                _ => [],
            };
            foreach (var method in methods.OfType<IMethodSymbol>())
            {
                yield return method;
            }
        }
    }

    /// <summary>Adds what the code changes itself, and what it calls.</summary>
    public void Propagate(MethodEffects.Propagation exclusive, MethodEffects.Propagation replacing)
    {
        if (_body.Body is not { } body)
        {
            return;
        }

        bool isConstructor = Method.MethodKind == MethodKind.Constructor;
        foreach (var operation in body.DescendantsAndSelf())
        {
            bool isMoved = IsMoved(operation);

            // A returned reference that allows changes lends what it refers to exclusively, see ADR-0025.
            var changed = operation is IReturnOperation { ReturnedValue: { } returned } && Method.RefKind == RefKind.Ref ? returned : Changed(operation);
            if ((isMoved ? operation : changed) is { } place)
            {
                if (!isConstructor && IsPartOfThis(place) && Setter(place) is null)
                {
                    exclusive.Add(Pattern);
                }

                if ((isMoved || operation is ISimpleAssignmentOperation) && IsOwner(place.Type) && IsVisibleToCaller(place, isConstructor))
                {
                    replacing.Add(Pattern);
                }
            }

            foreach (var (callee, receiver) in Called(operation))
            {
                bool isPartOfThis = !isConstructor && receiver is not null && IsPartOfThis(receiver);
                _program.AddCall(this, callee, isPartOfThis ? exclusive : null, replacing);
            }
        }
    }

    /// <summary>
    /// Whether the operation is a place from which the surrounding expression moves the owner, which leaves null there.
    /// Everything that is not known to do something else with an owner moves it. A lent object is borrowed instead.
    /// </summary>
    private bool IsMoved(IOperation operation) =>
        operation is IFieldReferenceOperation or IPropertyReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation
        && IsOwner(operation.Type)
        && !IsLentContext(operation)
        && operation.Parent switch
        {
            IFieldReferenceOperation or IPropertyReferenceOperation or IArrayElementReferenceOperation => false,
            IInvocationOperation invocation => invocation.Instance != operation,
            IArgumentOperation { Parameter.RefKind: not RefKind.None } => false,
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } } => false,
            ISimpleAssignmentOperation assignment => !assignment.IsRef && assignment.Target != operation && assignment.Target is not IDiscardOperation,
            IConditionalOperation conditional => !IsDiscarded(conditional),
            IForEachLoopOperation => false,
            IConversionOperation { Parent: IForEachLoopOperation } => false,
            IConversionOperation { Parent: { } parent } => NullTest.Find(parent) is null,
            IIsPatternOperation => false,
            _ => true,
        };

    /// <summary>
    /// Whether C# only loads the value and drops it, as in <c>_ = c ? x : y;</c>. A discard does not move an owner, see
    /// ADR-0026.
    /// </summary>
    private static bool IsDiscarded(IOperation value) => value.Parent switch
    {
        ISimpleAssignmentOperation { Target: IDiscardOperation } assignment => assignment.Value == value,
        IConditionalOperation conditional => conditional.Condition != value && IsDiscarded(conditional),
        _ => false,
    };

    /// <summary>The place that an operation writes or borrows exclusively.</summary>
    private IOperation? Changed(IOperation operation) => operation switch
    {
        ISimpleAssignmentOperation { IsRef: true } => null, // Only lets a reference refer to a part of what it refers to now.
        ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } when IsLentLocal(local) => null, // The same.
        IAssignmentOperation assignment => assignment.Target, // Simple and compound.
        IIncrementOrDecrementOperation increment => increment.Target,
        IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => argument.Value,
        IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: { RefKind: RefKind.Ref } local }, Value: var value } when !IsWalker(local) => value,
        _ => null,
    };

    private static IMethodSymbol? Setter(IOperation place) =>
        place is IPropertyReferenceOperation { Property: { SetMethod: { } setter } property } && SubsetTypes.BackingField(property.OriginalDefinition) is null
            ? setter
            : null;

    /// <summary>The methods that an operation can call, with their objects.</summary>
    private IEnumerable<(IMethodSymbol Callee, IOperation? Receiver)> Called(IOperation operation)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                yield return (invocation.TargetMethod, invocation.Instance);
                break;
            case IObjectCreationOperation { Constructor: { } constructor }:
                yield return (constructor, null);
                break;
            case IBinaryOperation { OperatorMethod: { } @operator }:
                yield return (@operator, null);
                break;
            case IUnaryOperation { OperatorMethod: { } @operator }:
                yield return (@operator, null);
                break;
            case IPropertyReferenceOperation { Property.GetMethod: { } getter } reference:
                yield return (getter, reference.Instance);
                break;
            default:
                if (operation is ICompoundAssignmentOperation { OperatorMethod: { } used })
                {
                    yield return (used, null);
                }

                if (Changed(operation) is { } place && Setter(place) is { } setter)
                {
                    yield return (setter, ((IPropertyReferenceOperation)place).Instance);
                }

                break;
        }
    }

    /// <summary>A new object is not visible to the caller, so its constructor can store owners in it.</summary>
    private static bool IsVisibleToCaller(IOperation place, bool isConstructor) => place switch
    {
        ILocalReferenceOperation { Local.RefKind: RefKind.None } or IParameterReferenceOperation { Parameter.RefKind: RefKind.None } => false,
        IFieldReferenceOperation { Instance: IInstanceReferenceOperation } or IPropertyReferenceOperation { Instance: IInstanceReferenceOperation } => !isConstructor,
        _ => true,
    };

    /// <summary>Also a part of an object that something on the way lends, see ADR-0025.</summary>
    private bool IsPartOfThis(IOperation place) => place switch
    {
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => true,
        IFieldReferenceOperation { Instance: { } container } => IsPartOfThis(container),
        IPropertyReferenceOperation { Instance: { } container } => IsPartOfThis(container),
        IArrayElementReferenceOperation element => IsPartOfThis(element.ArrayReference),
        IInvocationOperation invocation when IsLending(invocation) =>
            (invocation.Instance is { } receiver && IsPartOfThis(receiver))
            || invocation.Arguments.Any(a => a.Parameter?.RefKind is RefKind.Ref or RefKind.In && IsPartOfThis(a.Value)),
        IConversionOperation { Operand: var operand } => IsPartOfThis(operand),
        ILocalReferenceOperation { Local: var local } when IsLentLocal(local) && Initializer(local) is { } initializer => IsPartOfThis(initializer),
        _ => false,
    };
}
