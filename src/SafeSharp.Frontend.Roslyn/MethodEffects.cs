using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// What calling one method can change, directly or through other calls, and what it does with the objects that it borrows.
/// For generic code, some of its type parameters stand for owners and the others for values, see
/// <see cref="ProgramEffects"/>.
/// </summary>
/// <param name="owners">See <see cref="ProgramEffects"/>: which type parameters stand for owners.</param>
internal sealed partial class MethodEffects(ProgramEffects program, MethodBody body, string owners)
{
    private readonly ProgramEffects _program = program;
    private readonly IMethodSymbol _method = body.Symbol;

    /// <summary>Also those of the initializers that a constructor runs first.</summary>
    private readonly IOperation[] _operations =
    [
        .. body.Initializers.SelectMany(i => MethodBody.OperationsIn(i.Value)),
        .. body.Body is { } block ? MethodBody.OperationsIn(block) : [],
    ];


    /// <summary>
    /// Whether an instance method changes its object or passes it on to something that can. It then borrows the object
    /// exclusively, while all others share it. C# has no syntax for this on classes, so it is inferred, see ADR-0009.
    /// </summary>
    public bool IsExclusive { get; private set; }

    /// <summary>What the method can store in, or move out of, places that its caller can see.</summary>
    public ReplacedOwners Replaced { get; set; } = new();

    /// <summary>Finds the effects of all methods that can call each other.</summary>
    public static void Infer(IReadOnlyCollection<MethodEffects> methods)
    {
        FindLending(methods);

        // Whether a ref variable only walks depends on whether the methods of structs that it calls change them. Those never
        // lend, so a first round without walkers is right for them. The second round has the walkers.
        Propagate(methods);
        foreach (var method in methods)
        {
            method.FindWalkers();
        }

        Propagate(methods);
    }

    /// <summary>Every method that the code or an initializer of a field can call, as the operations refer to it.</summary>
    public IEnumerable<IMethodSymbol> AllCallees()
    {
        foreach (var operation in _operations)
        {
            foreach (var (method, _) in Sequences.CalledBy(operation))
            {
                yield return method;
            }

            switch (operation)
            {
                case IInvocationOperation invocation:
                    yield return invocation.TargetMethod;
                    break;
                case IDeconstructionAssignmentOperation deconstruction:
                    foreach (var (method, _) in Deconstruction.Of(deconstruction).Calls())
                    {
                        yield return method;
                    }
                    break;
                case IMethodReferenceOperation { Method: var named }:
                    yield return named;
                    break;
                case IObjectCreationOperation { Constructor: { } constructor }:
                    yield return constructor;
                    break;
                case IBinaryOperation { OperatorMethod: { } @operator }:
                    yield return @operator;
                    break;
                case IUnaryOperation { OperatorMethod: { } @operator }:
                    yield return @operator;
                    break;
                case ICompoundAssignmentOperation { OperatorMethod: { } @operator }:
                    yield return @operator;
                    break;
                case var _ when PropertyUse.Of(operation) is { Property: var property }:
                    if (property.GetMethod is { } getter)
                    {
                        yield return getter;
                    }

                    if (property.SetMethod is { } setter)
                    {
                        yield return setter;
                    }

                    break;
                case ICollectionExpressionOperation { Type: INamedTypeSymbol list }:
                    foreach (var used in StandardLibrary.CreatorsOf(list))
                    {
                        yield return used;
                    }

                    break;
            }
        }
    }

    /// <summary>The methods of its interface that code in an interface calls on its own object.</summary>
    public IEnumerable<IMethodSymbol> CalledOnThis() =>
        _operations.OfType<IInvocationOperation>().Where(c => c.Instance is IInstanceReferenceOperation && IsDeclaration(c.TargetMethod)).Select(c => c.TargetMethod);

    /// <summary>Whether a type in the code of the method is that of an object or array.</summary>
    public bool IsOwner(ITypeSymbol? type) => type is ITypeParameterSymbol parameter ? StandsForOwner(parameter) : SubsetTypes.IsOwner(type);

    /// <summary>Whether a value of a type in the code of the method moves: an object, an array, or a struct with one.</summary>
    public bool IsMoved(ITypeSymbol? type) => IsOwner(type) || IsMovedStruct(type);

    /// <summary>In the code of the library, it depends on the type parameters whether a result, an option or a case of one moves.</summary>
    private bool IsMovedStruct(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Struct, TypeArguments: { IsEmpty: false } arguments } && StandardLibrary.IsDeclaredIn(type)
            ? (((INamedTypeSymbol)type).IsUnion || SubsetTypes.IsCase(type)) && arguments.Any(IsMoved)
            : SubsetTypes.IsMovedStruct(type);

    /// <summary>
    /// The field that a use of a property reads or writes, or null if it calls an accessor. Also the one in which a case of a result has an
    /// object: calling its getter would lend the object from a copy of the case, see ADR-0030, section 9.
    /// </summary>
    public IFieldSymbol? FieldOf(IPropertySymbol property) => ContentField(property) ?? SubsetTypes.BackingField(property.OriginalDefinition);

    private IFieldSymbol? ContentField(IPropertySymbol property) =>
        SubsetTypes.IsContentOfCase(property) && IsMoved(property.Type) ? SubsetTypes.FieldOfContent(property) : null;

    /// <summary>Whether a call takes the whole result or option that it is made on.</summary>
    private static bool IsTaken(IInvocationOperation call, IOperation instance) =>
        call.Instance == instance && StandardLibrary.FindTaking(call.TargetMethod) is not null;

    /// <summary>
    /// Whether an expression can store another object or array in an existing place, so that an object of some type is no
    /// longer where it was. Outside of calls, only a whole statement can. An expression can also move an object out of a
    /// place, but ownership analysis reports every later use of that place.
    /// </summary>
    /// <param name="canContain">
    /// Whether an object of a type can be the one in question or contain it. Its argument has the type parameters of this
    /// method.
    /// </param>
    public bool MayReplaceOwner(IOperation expression, Func<ITypeSymbol, bool> canContain) =>
        expression.DescendantsAndSelf().Any(Delegates.IsCall) || expression.DescendantsAndSelf().SelectMany(Called).Any(c => MayReplaceOwner(c.Callee, canContain));

    /// <param name="callee">What the code of this method calls.</param>
    public bool MayReplaceOwner(IMethodSymbol callee, Func<ITypeSymbol, bool> canContain) => Find(callee) is { Replaced: var replaced }
        && (replaced.IsAny || replaced.In(_program.Compilation, ProgramSymbols.Implementation(callee)).Any(canContain));

    /// <summary>
    /// Whether evaluating an expression changes no string that exists, so that one which C# has loaded before is still in its place. False
    /// for everything that is not known.
    /// </summary>
    public bool ChangesNoText(IOperation expression) => expression.DescendantsAndSelf().All(o => o switch
    {
        ILiteralOperation or ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation or IFieldReferenceOperation
            or IArrayElementReferenceOperation or IArgumentOperation or IConditionalOperation or ICoalesceOperation or IDefaultValueOperation => true,
        IConversionOperation { OperatorMethod: var used } => used is null,
        IUnaryOperation { OperatorMethod: var used } => used is null,
        IBinaryOperation { OperatorMethod: var used } => used is null or { ContainingType.SpecialType: SpecialType.System_String },
        IIncrementOrDecrementOperation { OperatorMethod: null, Target: var target } => IsStoredNumber(target),
        ICompoundAssignmentOperation { OperatorMethod: null, Target: var target } => IsStoredNumber(target),
        ISimpleAssignmentOperation { IsRef: false, Target: var target } => IsStoredNumber(target),
        IPropertyReferenceOperation { Property: var property, Instance: var instance } =>
            FieldOf(property) is not null || (property.GetMethod is { } getter && ChangesNothing(getter, instance)),
        IInvocationOperation { TargetMethod: var method, Instance: var instance, Arguments: var arguments } =>
            !Delegates.IsCall(o) && ChangesNothing(method, instance)
            && arguments.All(a => a.Parameter?.RefKind is RefKind.None or RefKind.In && (IsCopy(a.Value.Type) || IsNumberOrText(a.Parameter.Type))),
        _ => false,
    });

    private static bool IsNumberOrText(ITypeSymbol? type) => type is { IsValueType: true, SpecialType: not SpecialType.None } || SubsetTypes.IsString(type);

    /// <summary>Whether a place is a variable for a number, so that no accessor runs.</summary>
    private bool IsStoredNumber(IOperation place) => place.Type is { IsValueType: true, SpecialType: not SpecialType.None }
        && (place is not IPropertyReferenceOperation { Property: var property } || FieldOf(property) is not null);

    /// <summary>Whether a method that gets only values leaves everything as it is that its caller can see.</summary>
    private bool ChangesNothing(IMethodSymbol callee, IOperation? receiver) => Find(callee) is { } effects
        ? effects is { IsExclusive: false, Replaced.IsAny: false }
        : receiver is null || IsNumberOrText(receiver.Type);

    private MethodEffects? Find(IMethodSymbol callee) => _program.Find(callee, this);

    private bool StandsForOwner(ITypeParameterSymbol parameter) =>
        owners[parameter.Ordinal + (parameter.TypeParameterKind == TypeParameterKind.Method ? SubsetTypes.TypeArgumentsAround(_method).Length : 0)] == '1';

    private bool IsCopy(ITypeSymbol? type) => type is ITypeParameterSymbol parameter ? !StandsForOwner(parameter) : SubsetTypes.IsCopy(type);

    /// <inheritdoc cref="SubsetTypes.IsObjectElement"/>
    private bool IsObjectElement(ITypeSymbol type) => SubsetTypes.IsObjectElement(type) && IsOwner(type);

    private static void Propagate(IReadOnlyCollection<MethodEffects> methods)
    {
        var exclusive = new Propagation();
        var replacing = new ReplacedOwners.Propagation(methods.First()._program.Compilation);
        foreach (var method in methods)
        {
            method.FindDirectEffects(exclusive, replacing);
        }

        var isExclusive = exclusive.Run();
        replacing.Run();
        foreach (var method in methods)
        {
            method.IsExclusive = isExclusive.Contains(method);
            method.Replaced = replacing.Get(method);
        }
    }

    /// <summary><c>System.Diagnostics.Contracts.PureAttribute</c>.</summary>
    public static bool IsPure(ITypeSymbol? attribute) => attribute?.ToDisplayString() == "System.Diagnostics.Contracts.PureAttribute";

    /// <summary>
    /// Whether the method belongs to an interface. There is no code to look at, or a type can have other code, so its declaration says what
    /// every implementation keeps to, and callers rely on no more than that, see ADR-0034.
    /// </summary>
    public static bool IsDeclaration(IMethodSymbol method) => method is { MethodKind: not MethodKind.LocalFunction, ContainingType.TypeKind: TypeKind.Interface };

    /// <summary>Whether a method of an interface can change its object, as far as its declaration says.</summary>
    public static bool LacksPure(IMethodSymbol declaration) =>
        IsDeclaration(declaration) && !StandardLibrary.IsPureForThreads(declaration) && !Comparisons.IsInterface(declaration.ContainingType) && !declaration.GetAttributes().Any(a => IsPure(a.AttributeClass));

    private void FindDirectEffects(Propagation exclusive, ReplacedOwners.Propagation replacing)
    {
        if (Comparisons.IsInterface(_method.ContainingType))
        {
            return; // Its method gets nothing that it could change.
        }

        if (IsDeclaration(_method))
        {
            replacing.AddAny(this);
            if (LacksPure(_method))
            {
                exclusive.Add(this);
            }
        }

        if (StandardLibrary.IsForThreads(_method))
        {
            // Other threads can have the same lock, so its content is not a part of the object that its owner could rely on. Nothing
            // behind the parameters of Threads.Run can change.
            if (StandardLibrary.IsLock(_method.ContainingType))
            {
                replacing.AddAny(this);
            }

            return;
        }

        bool isConstructor = _method.MethodKind == MethodKind.Constructor;
        foreach (var operation in _operations)
        {
            if (Delegates.IsCall(operation) || (operation is IForEachLoopOperation loop && LoopSource.Of(loop).Collection is var source && Sequences.IsSequence(source.Type) && Delegates.VariableOf(Sequences.Unwrap(source)) is not null))
            {
                replacing.AddAny(this); // Whatever its lambda captured, see ADR-0049, or its iterator changes.
            }

            bool isMoved = IsMoved(operation);

            // A returned reference that allows changes lends what it refers to exclusively, see ADR-0025.
            var changed = operation is IReturnOperation { ReturnedValue: { } returned } && _method.RefKind == RefKind.Ref && IsReturn(operation) ? returned : Deconstruction.IsTarget(operation) ? operation : Changed(operation);
            if ((isMoved ? operation : changed) is { } place)
            {
                if (!isConstructor && IsPartOfThis(place) && Setter(place) is null)
                {
                    exclusive.Add(this);
                }

                if ((isMoved || operation is ISimpleAssignmentOperation or ICoalesceAssignmentOperation || Deconstruction.IsTarget(operation)) && IsMoved(place.Type) && IsVisibleToCaller(place, isConstructor))
                {
                    replacing.Add(this, place.Type!);
                }
            }

            foreach (var (method, receiver) in Called(operation))
            {
                if (Find(method) is not { } callee)
                {
                    continue;
                }

                bool changesThis = !isConstructor && receiver is not null && IsPartOfThis(receiver);
                bool isKnown = callee._program != _program;
                replacing.AddCall(this, callee, ProgramSymbols.Implementation(method), isKnown ? callee.Replaced : null);
                if (isKnown)
                {
                    // Of the library, whose effects are already known.
                    if (callee.IsExclusive && changesThis)
                    {
                        exclusive.Add(this);
                    }

                    continue;
                }

                if (changesThis)
                {
                    exclusive.AddCall(this, callee);
                }
            }
        }
    }

    /// <summary>
    /// Whether the operation is a place from which the surrounding expression moves the owner, which leaves null there.
    /// Everything that is not known to do something else with an owner moves it. A lent object is borrowed instead.
    /// </summary>
    private bool IsMoved(IOperation operation) =>
        (operation is IFieldReferenceOperation or IPropertyReferenceOperation or IImplicitIndexerReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation && IsOwner(operation.Type)
            || IsPlaceOfMovedStruct(operation))
        && !SubsetTypes.IsReceiver((operation as IParameterReferenceOperation)?.Parameter)
        && !IsLentContext(operation)
        && SpanTypes.FindLoan(operation) is null // It stays where it is, see ADR-0050.
        && operation.Parent switch
        {
            IFieldReferenceOperation or IPropertyReferenceOperation or IImplicitIndexerReferenceOperation or IArrayElementReferenceOperation or IPropertySubpatternOperation => false,
            IConditionalAccessOperation access => access.Operation != operation,
            IInvocationOperation invocation => invocation.Instance != operation || IsTaken(invocation, operation),
            IArgumentOperation { Parameter: var parameter } when SubsetTypes.IsReceiver(parameter) => false,
            IArgumentOperation argument when PlatformMethods.ReadsElements(argument) || Delegates.IsLentTo(argument) || LendingMember.KindOf(argument) != RefKind.None => false,
            IArgumentOperation argument when Comparisons.IsLent(argument) => false,
            IConversionOperation { Parent: IArgumentOperation argument } when LendingMember.KindOf(argument) != RefKind.None => false,
            IConversionOperation { Parent: IArgumentOperation argument } when Delegates.IsLentTo(argument) => false, // Behind an interface.
            IMethodReferenceOperation => false, // A delegate for a method of the object borrows it.
            IArgumentOperation { Parameter.RefKind: not RefKind.None } or IDeclarationExpressionOperation => false,
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } } => false,
            ISimpleAssignmentOperation assignment => !assignment.IsRef && assignment.Target != operation && assignment.Target is not IDiscardOperation,
            IConditionalOperation conditional => !IsDiscarded(conditional),
            IForEachLoopOperation => false,
            ITupleOperation => !Deconstruction.IsPartOfTargets(operation) && DeconstructedBy(operation) is null, // The variables of a loop over a dictionary borrow.
            IDeconstructionAssignmentOperation => DeconstructedBy(operation) is null,
            IConversionOperation { Parent: IForEachLoopOperation } => false,
            IConversionOperation { Parent: IArgumentOperation { Parameter.RefKind: not RefKind.None } } => false, // Lent, see ADR-0051.
            IConversionOperation conversion when Sequences.CollectionOf(conversion) is not null => false, // Lent to a loop, see ADR-0053.
            IConversionOperation { Parent: { } parent } => NullTest.Find(parent) is null,
            IIsPatternOperation or IIsTypeOperation or ISwitchOperation or ISwitchExpressionOperation => VariablesOf(operation).Any(v => !IsLentLocal(v)),
            IReturnOperation => _method.RefKind == RefKind.None || !IsReturn(operation.Parent), // A reference to the place, which stays as it is.
            _ => true,
        };

    /// <summary>Also <c>this</c>, which is a place in a method of a struct. A property with a body gives a new value.</summary>
    private bool IsPlaceOfMovedStruct(IOperation operation) =>
        (operation is IFieldReferenceOperation or ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation
            || operation is IPropertyReferenceOperation { Property: var property } && FieldOf(property) is not null)
        && IsMovedStruct(operation.Type);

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
        var _ when SpanTypes.FindLoan(operation) == true => operation, // The array of which a span is made.
        ISimpleAssignmentOperation { IsRef: true } => null, // Only lets a reference refer to a part of what it refers to now.
        ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: var local } } when IsLentLocal(local) => null, // The same.
        IAssignmentOperation assignment => assignment.Target, // Simple and compound.
        IIncrementOrDecrementOperation increment => increment.Target,
        IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => argument.Value,
        IArgumentOperation argument when LendingMember.KindOf(argument) == RefKind.Ref => LendingMember.LentBy(argument),
        IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: { RefKind: RefKind.Ref } local }, Value: var value } when !IsWalker(local) => value,
        _ => null,
    };

    private IMethodSymbol? Setter(IOperation place) =>
        PropertyUse.Of(place) is { Property: { SetMethod: { } setter } property } && FieldOf(property) is null
            ? setter
            : null;

    /// <summary>The methods that an operation can call, with their objects.</summary>
    private IEnumerable<(IMethodSymbol Callee, IOperation? Receiver)> Called(IOperation operation)
    {
        foreach (var called in Sequences.CalledBy(operation))
        {
            yield return called;
        }

        if (Deconstruction.IsTarget(operation))
        {
            if (Setter(operation) is { } assigned)
            {
                yield return (assigned, PropertyUse.Of(operation)!.Value.Instance);
                yield break;
            }
        }
        else if (operation is IDeconstructionAssignmentOperation deconstruction)
        {
            foreach (var (method, value) in Deconstruction.Of(deconstruction).Calls())
            {
                yield return (method, IsCopy(value?.Type) ? null : value); // It gets a copy of a struct.
            }
        }

        switch (operation)
        {
            case IInvocationOperation invocation:
                yield return (invocation.TargetMethod, SubsetTypes.ReceiverOf(invocation));
                break;
            case IMethodReferenceOperation named: // Only creates a delegate, but what it calls can then change the object.
                yield return (named.Method, named.Instance);
                break;
            case IRecursivePatternOperation { DeconstructSymbol: IMethodSymbol deconstruct } when !SmallTypes.HasParts(deconstruct):
                yield return (deconstruct, null); // It only calculates, see PatternForms.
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
            case var _ when PropertyUse.Of(operation) is { Property: { GetMethod: { } getter } property, Instance: var instance } && ContentField(property) is null:
                yield return (getter, instance);
                break;
            default:
                if (operation is ICompoundAssignmentOperation { OperatorMethod: { } used })
                {
                    yield return (used, null);
                }

                if (Changed(operation) is { } place && Setter(place) is { } setter)
                {
                    yield return (setter, PropertyUse.Of(place)!.Value.Instance);
                }

                break;
        }
    }

    /// <summary>A new object is not visible to the caller, so its constructor or initializer can store owners in it.</summary>
    private bool IsVisibleToCaller(IOperation place, bool isConstructor)
    {
        return place switch
        {
            _ when CapturedParameters.IsUse(place) => !isConstructor,
            ILocalReferenceOperation { Local.RefKind: RefKind.None } => false,
            IParameterReferenceOperation { Parameter: { RefKind: RefKind.None } parameter } => Comparisons.IsLent(parameter),
            IFieldReferenceOperation { Instance: IInstanceReferenceOperation self } => IsOldObject(self),
            IPropertyReferenceOperation { Instance: IInstanceReferenceOperation self } => IsOldObject(self),

            // A part of a struct is where the struct is.
            IFieldReferenceOperation { Instance: { Type.IsValueType: true } container } => IsVisibleToCaller(container, isConstructor),
            IPropertyReferenceOperation { Instance: { Type.IsValueType: true } container, Property: var property } when FieldOf(property) is not null =>
                IsVisibleToCaller(container, isConstructor),
            _ => true,
        };

        bool IsOldObject(IInstanceReferenceOperation self) => self.ReferenceKind == InstanceReferenceKind.ContainingTypeInstance && !isConstructor;
    }

    /// <summary>Also a part of an object that something on the way lends, see ADR-0025.</summary>
    private bool IsPartOfThis(IOperation place) => place switch
    {
        _ when SubsetTypes.IsThis(place) || CapturedParameters.IsUse(place) => true,
        IFieldReferenceOperation { Instance: { } container } => IsPartOfThis(container),
        _ when PropertyUse.Of(place) is { Instance: { } container } => IsPartOfThis(container),
        IConditionalAccessInstanceOperation instance => IsPartOfThis(ConditionalAccess.ObjectOf(instance)),
        IArrayElementReferenceOperation element => IsPartOfThis(element.ArrayReference),
        IInvocationOperation invocation when IsLending(invocation) =>
            (SubsetTypes.ReceiverOf(invocation) is { } receiver && IsPartOfThis(receiver))
            || invocation.Arguments.Any(a => a.Parameter?.RefKind is RefKind.Ref or RefKind.In && IsPartOfThis(a.Value)),
        IConversionOperation { Operand: var operand } => IsPartOfThis(operand),
        ILocalReferenceOperation { Local: var local } when IsLentLocal(local) && SourceOf(local) is { } source => IsPartOfThis(source),
        _ => false,
    };

    /// <summary>Finds the methods with some property and their direct and indirect callers.</summary>
    private sealed class Propagation
    {
        private readonly Dictionary<MethodEffects, List<MethodEffects>> _callers = [];
        private readonly Stack<MethodEffects> _pending = new();

        public void Add(MethodEffects method) => _pending.Push(method);

        public void AddCall(MethodEffects caller, MethodEffects callee)
        {
            if (!_callers.TryGetValue(callee, out var callers))
            {
                _callers.Add(callee, callers = []);
            }

            callers.Add(caller);
        }

        public HashSet<MethodEffects> Run()
        {
            var found = new HashSet<MethodEffects>();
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
