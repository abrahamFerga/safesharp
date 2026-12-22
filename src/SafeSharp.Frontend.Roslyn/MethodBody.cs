using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The validated code of a method, constructor or accessor of the program, before generic instantiation.</summary>
/// <param name="Body">Null for a constructor that only exists because of field initializers or owners.</param>
/// <param name="Initializers">For constructors: the values of fields, in the order in which C# evaluates them.</param>
internal sealed record MethodBody(
    IMethodSymbol Symbol,
    IBlockOperation? Body,
    ImmutableArray<(IFieldSymbol Field, IOperation Value)> Initializers);

/// <summary>What calling the methods of a program can change, directly or through other calls.</summary>
internal sealed partial class MethodEffects
{
    private HashSet<ISymbol> _exclusive = new(SymbolEqualityComparer.Default);
    private HashSet<ISymbol> _replacingOwners = new(SymbolEqualityComparer.Default);

    public MethodEffects(IReadOnlyCollection<MethodBody> bodies)
    {
        FindLending(bodies);

        // Whether a ref variable only walks depends on whether the methods of structs that it calls change them. Those never
        // lend, so a first round without walkers is right for them. The second round has the walkers.
        Propagate(bodies);
        FindWalkers(bodies);
        Propagate(bodies);
    }

    private void Propagate(IReadOnlyCollection<MethodBody> bodies)
    {
        var exclusive = new Propagation();
        var replacing = new Propagation();
        foreach (var (method, body, _) in bodies.Where(b => b.Body is not null))
        {
            bool isConstructor = method.MethodKind == MethodKind.Constructor;
            foreach (var operation in body!.DescendantsAndSelf())
            {
                bool isMoved = IsMoved(operation, method);

                // A returned reference that allows changes lends what it refers to exclusively, see ADR-0025.
                var changed = operation is IReturnOperation { ReturnedValue: { } returned } && method.RefKind == RefKind.Ref ? returned : Changed(operation);
                if ((isMoved ? operation : changed) is { } place)
                {
                    if (!isConstructor && IsPartOfThis(place) && Setter(place) is null)
                    {
                        exclusive.Add(method);
                    }

                    if ((isMoved || operation is ISimpleAssignmentOperation) && SubsetTypes.IsOwner(place.Type) && IsVisibleToCaller(place, isConstructor))
                    {
                        replacing.Add(method);
                    }
                }

                foreach (var (callee, receiver) in Called(operation))
                {
                    if (EffectsInLibrary(callee) is { } known)
                    {
                        if (known.ReplacesOwner)
                        {
                            replacing.Add(method);
                        }

                        if (known.IsExclusive && !isConstructor && receiver is not null && IsPartOfThis(receiver))
                        {
                            exclusive.Add(method);
                        }

                        continue;
                    }

                    replacing.AddCall(method, callee);
                    if (!isConstructor && receiver is not null && IsPartOfThis(receiver))
                    {
                        exclusive.AddCall(method, callee);
                    }
                }
            }
        }

        _exclusive = exclusive.Run();
        _replacingOwners = replacing.Run();
    }

    /// <summary>
    /// Whether an instance method changes its object or passes it on to something that can. It then borrows the object
    /// exclusively, while all others share it. C# has no syntax for this on classes, so it is inferred, see ADR-0009.
    /// </summary>
    public bool IsExclusive(IMethodSymbol method) => EffectsInLibrary(method)?.IsExclusive ?? _exclusive.Contains(method.OriginalDefinition);

    /// <summary>
    /// Whether an expression can store another object or array in an existing place. Outside of calls, only a whole
    /// statement can. An expression can also move an object out of a place, but ownership analysis reports every later use
    /// of that place.
    /// </summary>
    public bool MayReplaceOwner(IOperation expression) =>
        expression.DescendantsAndSelf().SelectMany(Called).Any(c => EffectsInLibrary(c.Callee)?.ReplacesOwner ?? _replacingOwners.Contains(c.Callee.OriginalDefinition));

    /// <summary>The library never calls the program, so its effects are the same for every program.</summary>
    /// <param name="method">Of the program, of the library, or of .NET.</param>
    private static (bool IsExclusive, bool ReplacesOwner)? EffectsInLibrary(IMethodSymbol method)
    {
        var implementation = StandardLibrary.Contains(method) ? method : PlatformMethods.IsVerified(method) ? null : StandardLibrary.FindMethod(method);
        return implementation is null
            ? null
            : (StandardLibrary.Instance.Effects._exclusive.Contains(implementation.OriginalDefinition),
               StandardLibrary.Instance.Effects._replacingOwners.Contains(implementation.OriginalDefinition));
    }

    /// <summary>
    /// Whether the operation is a place from which the surrounding expression moves the owner, which leaves null there.
    /// Everything that is not known to do something else with an owner moves it. A lent object is borrowed instead.
    /// </summary>
    private bool IsMoved(IOperation operation, IMethodSymbol method) =>
        operation is IFieldReferenceOperation or IPropertyReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation
        && SubsetTypes.IsOwner(operation.Type)
        && !IsLentContext(operation, method)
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

    /// <summary>Finds the methods with some property and their direct and indirect callers.</summary>
    private sealed class Propagation
    {
        private readonly Dictionary<ISymbol, List<IMethodSymbol>> _callers = new(SymbolEqualityComparer.Default);
        private readonly Stack<IMethodSymbol> _pending = new();

        public void Add(IMethodSymbol method) => _pending.Push(method);

        public void AddCall(IMethodSymbol caller, IMethodSymbol callee)
        {
            if (!_callers.TryGetValue(callee.OriginalDefinition, out var callers))
            {
                _callers.Add(callee.OriginalDefinition, callers = []);
            }

            callers.Add(caller);
        }

        public HashSet<ISymbol> Run()
        {
            var found = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            while (_pending.TryPop(out var method))
            {
                if (found.Add(method) && _callers.TryGetValue(method, out var callers))
                {
                    callers.ForEach(_pending.Push);
                }
            }

            return found;
        }
    }
}
