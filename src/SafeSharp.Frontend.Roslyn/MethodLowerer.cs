using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Lowers one validated method body to MIR. Every read of a variable is copied to a fresh temporary at the point where
/// C# evaluates it, so later side effects in the same expression cannot change an operand that was already evaluated.
/// Owners and structs with owners are moved to the temporary instead, and strings are shared. The end of the scope of every owner and string is marked; ownership analysis decides
/// later whether there is an object to free. If it reports an error, the resulting MIR is not valid. The ends of local
/// references are left to <see cref="ReferenceLiveness"/>.
/// </summary>
internal sealed partial class MethodLowerer
{
    private readonly ProgramSymbols _symbols;
    private readonly DiagnosticSink _sink;
    private IMethodSymbol _method;

    /// <summary>For a method of an interface: the type of its object or struct.</summary>
    private ITypeSymbol? _receiver;

    /// <summary>Whether this lowers the code of an interface for itself, see <see cref="ProgramSymbols.GetInterfaceCode"/>.</summary>
    private bool _isInterfaceCode;
    private TypeArguments _arguments;

    /// <summary>What the code does with owners, with these type arguments.</summary>
    private MethodEffects _effects;
    private bool _isOfLibrary;
    private readonly List<MirLocal> _locals = [];
    private Dictionary<ISymbol, LocalId> _variables = new(SymbolEqualityComparer.Default);
    private readonly List<BlockBuilder> _blocks = [];

    /// <summary>Owners, strings and reference parameters of each open scope, innermost last.</summary>
    private readonly List<List<LocalId>> _scopes = [];

    /// <summary>The loops and switches around the current statement, innermost last.</summary>
    private List<JumpTarget> _jumpTargets = [];

    /// <summary>
    /// In a constructor, the locals that hold the fields until the object is created at the end. Until then nothing can
    /// see an object without all of its owners.
    /// </summary>
    private Dictionary<ISymbol, LocalId>? _fields;

    /// <summary>The object or struct of an instance method.</summary>
    private Place? _this;

    /// <summary>For a method that lends an object: whether this version lends it exclusively, see ADR-0025.</summary>
    private bool _lendsExclusively;

    /// <summary>The new object or struct that an object initializer is filling.</summary>
    private Place _initialized;
    private BlockBuilder _current;

    /// <summary>The variables with lent objects through which the method changes something.</summary>
    private ImmutableHashSet<ILocalSymbol> _exclusiveLentLocals = [];

    /// <summary>Variables that have a value from the start of the method to each of its ends.</summary>
    private readonly List<LocalId> _untilReturn = [];

    /// <summary>Variables of loops whose changes are already reported, because the loop cannot change its array.</summary>
    private readonly HashSet<ILocalSymbol> _reportedAsShared = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// The temporaries with a shared reference that a call returns, by the call: of a method, property or indexer that
    /// returns with <c>ref readonly</c>, or that lends an object only for reading. These have no name for messages.
    /// </summary>
    private readonly Dictionary<LocalId, IOperation> _sharedResults = [];

    /// <summary>The temporaries of <see cref="_sharedResults"/> whose change is already reported where they were lent.</summary>
    private readonly HashSet<LocalId> _reportedResults = [];

    /// <summary>Whether the errors here do not depend on what uses the method, see <see cref="ProgramSymbols.StandsForItself(MethodInstance)"/>.</summary>
    private bool _standsForItself;
    private readonly ImmutableArray<DelegateShape> _given;

    /// <summary>What is being lowered, also while the code of an iterator is.</summary>
    private readonly MethodInstance _instance;

    private MethodLowerer(MethodInstance instance, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var (method, lendsExclusively, _, receiver) = instance;
        _method = method;
        _lambda = instance.Lambda;
        _given = instance.Delegates;
        _standsForItself = symbols.StandsForItself(instance);
        _receiver = receiver ?? _lambda?.Receiver;
        _instance = instance;
        _symbols = symbols;
        _sink = sink;
        _lendsExclusively = symbols.LendsExclusively(method, lendsExclusively);
        _arguments = new TypeArguments(symbols.Effects.Compilation, method);
        _isOfLibrary = StandardLibrary.Contains(method);
        _current = NewBlock();
        _scopes.Add([]);
        if (_lambda is { } lambda)
        {
            _effects = lambda.Method is null ? null! : symbols.Effects.Of(method); // Code that is not known is only declared.
            NewLocal(lambda.ReturnType, MirLocalKind.Return, name: null);
            if (lambda.Captured.FirstOrDefault(c => c.Variable is null) is { Type: { } self })
            {
                _this = new Place(NewVariable(self, MirLocalKind.Parameter, "this", isScoped: true)).Referent();
            }

            return;
        }

        _effects = symbols.Effects.Of(method);
        bool isConstructor = method.MethodKind == MethodKind.Constructor;
        NewLocal(ReturnTypeOf(symbols, method, _lendsExclusively), MirLocalKind.Return, name: null);
        if (isConstructor)
        {
            _fields = new(SymbolEqualityComparer.Default);
        }
        else if (SubsetTypes.HasThis(method))
        {
            // C# does not let a struct return a reference to itself, so its methods only borrow it for the call. It can return an object in
            // itself, which a method then lends.
            var type = TypeOfThis(symbols, receiver ?? method.ContainingType, symbols.Effects.IsExclusive(method) || _lendsExclusively);
            _this = new Place(NewVariable(type, MirLocalKind.Parameter, "this", isScoped: (receiver ?? method.ContainingType).IsValueType && !symbols.Effects.Lends(method))).Referent();
        }
        else if (method.Parameters.FirstOrDefault() is { } self && SubsetTypes.IsReceiver(self))
        {
            var type = TypeOfThis(symbols, self.Type, symbols.Effects.IsExclusive(method) || _lendsExclusively);
            _this = new Place(NewVariable(type, MirLocalKind.Parameter, self.Name, isScoped: false)).Referent();
        }
    }

    private MirType ReturnType => _locals[0].Type;

    /// <summary>
    /// The type of what a method returns: a value, or a reference for a method that returns one or lends an object, see
    /// ADR-0025.
    /// </summary>
    /// <param name="method">With type arguments, not type parameters.</param>
    /// <param name="lendsExclusively">For a method that lends an object: whether the caller asks to change it.</param>
    private static MirType ReturnTypeOf(ProgramSymbols symbols, IMethodSymbol method, bool lendsExclusively)
    {
        if (Sequences.IsIterator(method))
        {
            return MirType.Void; // Its code is a part of the loop. On its own, it is only checked, see ADR-0053.
        }

        var type = symbols.ToMirType(method.MethodKind == MethodKind.Constructor ? method.ContainingType : method.ReturnType);
        if (method.RefKind != RefKind.None)
        {
            return MirType.Reference(type, isExclusive: method.RefKind == RefKind.Ref);
        }

        return symbols.Effects.Lends(method) ? MirType.Reference(type, symbols.LendsExclusively(method, lendsExclusively), isLent: true) : type;
    }

    /// <summary>
    /// The type of <c>this</c>. A method of a class gets a reference to its object, so it can neither replace it nor give it
    /// away. A method of a struct gets one to the place of the struct, which C# can assign as a whole. See ADR-0025.
    /// </summary>
    private static MirType TypeOfThis(ProgramSymbols symbols, ITypeSymbol container, bool isExclusive)
    {
        var type = symbols.ToMirType(container);
        return MirType.Reference(type, isExclusive, isLent: type.IsOwner);
    }

    public static MirMethod Lower(MethodInstance instance, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var method = instance.Method;
        bool hasArguments = instance.Lambda is null && method.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(method, symbols.Effects.Compilation.GetEntryPoint(CancellationToken.None));
        var lowerer = Start(instance, symbols, sink, hasArguments ? MirLocalKind.User : MirLocalKind.Parameter);
        lowerer._isInterfaceCode = instance is { Lambda: null, Receiver.TypeKind: TypeKind.Interface };
        var body = instance.Lambda is { Lambda: { } code } ? new MethodBody(instance.Method, code.Body, []) : symbols.BodyOf(instance.Method);
        lowerer._exclusiveLentLocals = lowerer._effects.ExclusiveLentLocals(lowerer._lendsExclusively);
        int parameterCount = hasArguments ? 0 : lowerer._locals.Count - 1;
        if (hasArguments)
        {
            // Nothing else calls this method, so it gets its arguments itself, see ADR-0045.
            var next = lowerer.NewBlock();
            lowerer.Terminate(new MirTerminator.Call(symbols.GetMethod(StandardLibrary.ProgramArguments), [], new Place(lowerer._variables[method.Parameters[0]]), next.Id, Span: null));
            lowerer._current = next;
        }

        if (instance.Lambda is null && Sequences.IsIterator(method))
        {
            lowerer.LowerIteratorAlone(body.Body!);
            return lowerer.Finish(parameterCount);
        }

        if (lowerer._fields is { } fields)
        {
            lowerer.LowerInitializers(body, fields);
        }

        if (body.Body is { } block)
        {
            lowerer.CopyAssignedSpans(block);
            lowerer.LowerStatement(block);
        }

        if (lowerer.ReturnType == MirType.Void || lowerer._fields is not null)
        {
            lowerer.LowerReturn(null);
        }

        return lowerer.Finish(parameterCount);
    }

    /// <summary>
    /// The method without its code, for the analysis of the methods that call it. It ends the program at once, which is valid
    /// for every signature.
    /// </summary>
    public static MirMethod Declare(MethodInstance instance, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var lowerer = Start(instance, symbols, sink);
        lowerer.Terminate(new MirTerminator.Fail(MirFailure.InvalidArgument));
        return lowerer.Finish(parameterCount: lowerer._locals.Count - 1);
    }

    /// <summary>One of the methods for which <see cref="StandardLibrary.IsForThreads"/> is true, see <see cref="MirTrustedBody"/>.</summary>
    public static MirMethod LowerForThreads(IMethodSymbol method, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var declared = Declare(new MethodInstance(method, LendsExclusively: false, InstanceUse.Native), symbols, sink);
        var arguments = new TypeArguments(symbols.Effects.Compilation, method);
        var receiver = method.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.None);
        MethodId[] called = [.. symbols.BodyOf(method).Body!.Descendants()
            .OfType<IInvocationOperation>()
            .Select(c => arguments.Apply(c.TargetMethod))
            .Select(m => symbols.GetMethod(m.ContainingType.TypeKind == TypeKind.Interface ? ProgramSymbols.FindImplementation(m, receiver) : m))];
        return declared with
        {
            Trusted = (method.Name, called) switch
            {
                ("Run", [var run]) => new MirParallelCall(run),
                ("Begin", [var execute]) => new MirStartedCall(execute),
                ("Change", [var change]) => new MirLockedCall(change),
                ("WaitFor", [var test, var change]) => new MirLockedCall(change, test),
                _ => throw Unexpected($"'{method}'"),
            },
        };
    }

    /// <summary>With a local for each parameter.</summary>
    private static MethodLowerer Start(MethodInstance instance, ProgramSymbols symbols, DiagnosticSink sink, MirLocalKind parameterKind = MirLocalKind.Parameter)
    {
        var lowerer = new MethodLowerer(instance, symbols, sink);
        if (instance.Lambda is { } lambda)
        {
            lowerer.DeclareParameters(lambda);
            return lowerer;
        }

        int delegates = 0;
        foreach (var parameter in instance.Method.OriginalDefinition.Parameters.Where(p => !SubsetTypes.IsReceiver(p)))
        {
            if (Delegates.IsShaped(parameter.Type))
            {
                lowerer.DeclareDelegate(parameter, instance.Delegates[delegates++], MirLocalKind.Parameter);
                continue;
            }

            var used = lowerer._method.Parameters[parameter.Ordinal];
            bool isScoped = parameter.ScopedKind != ScopedKind.None || parameter.RefKind == RefKind.Out || Comparisons.IsLent(used);
            lowerer.DeclareVariable(parameter, lowerer.ToMirType(parameter.Type, Comparisons.KindOf(used)), parameterKind, isScoped);
        }

        return lowerer;
    }

    /// <summary>Of the method that this lowers.</summary>
    private MethodId Id => _lambda is not null ? _lambda.Id!.Value
        : _receiver is null ? _symbols.GetMethod(_method, _lendsExclusively, _given)
        : _isInterfaceCode ? _symbols.GetInterfaceCode(_method)
        : _symbols.GetDeclaration(_method, _receiver);

    private MirMethod Finish(int parameterCount) => new(
        _instance.LoopCheck ?? Id,
        MethodName(),
        ReturnType,
        parameterCount,
        [.. _locals],
        BuildReachableBlocks())
    {
        IsOfLibrary = _isOfLibrary,
    };

    /// <summary>Overloads differ only by parameter types and type arguments, so the signature is part of the name.</summary>
    private string MethodName()
    {
        string TypeName(ITypeSymbol type)
        {
            // Arrays of arrays can be so deep that a string for each level would take most of the time.
            int depth = 0;
            for (; type is IArrayTypeSymbol array; type = array.ElementType)
            {
                depth++;
            }

            // MIR has no enums, so their names only appear here.
            string element = type is INamedTypeSymbol { TypeKind: TypeKind.Enum } ? $"Enum<{ProgramSymbols.NameOf(type)}>"
                : MirPrinter.TypeName(_symbols.Classes, _symbols.ToMirType(type));
            return string.Concat([.. Enumerable.Repeat("Own<", depth), element, .. Enumerable.Repeat("[]>", depth)]);
        }

        string Name(IParameterSymbol parameter)
        {
            string type = Delegates.IsShaped(parameter.Type) ? ProgramSymbols.NameOf(parameter.Type) : TypeName(parameter.Type);
            return Comparisons.KindOf(parameter) switch
            {
                RefKind.None => type,
                RefKind.In => $"in {type}",
                RefKind.Out => $"out {type}",
                _ => $"ref {type}",
            };
        }

        if (_lambda is { Lambda: null, Type: var called })
        {
            return $"any {ProgramSymbols.NameOf(called)}({string.Join(",", _lambda.Parameters.Select(p => MirPrinter.TypeName(_symbols.Classes, p)))})";
        }

        string arguments = _method.IsGenericMethod ? $"<{string.Join(",", _method.TypeArguments.Select(a => a.ToDisplayString()))}>" : "";
        string lending = !_symbols.HasBothWaysOfLending(_method) ? "" : _lendsExclusively ? " lending exclusively" : " lending shared";
        string kind = _receiver is null ? "" : _isInterfaceCode ? "code of " : $"{ProgramSymbols.NameOf(_receiver)} as ";
        return $"{kind}{ProgramSymbols.NameOf(_method.ContainingType)}.{NameOf(_method)}{arguments}({string.Join(",", _method.Parameters.Select(Name))}){lending}{(_lambda is null ? "" : " lambda")}";
    }

    /// <summary>With the names of the methods around a local function.</summary>
    private static string NameOf(ISymbol method) =>
        method is IMethodSymbol { MethodKind: MethodKind.LocalFunction, ContainingSymbol: IMethodSymbol container } ? $"{NameOf(container)}.{method.Name}" : method.Name;

    private static InvalidOperationException Unexpected(string what) =>
        new($"Lowering reached {what}, which validation should have rejected.");

    /// <summary>The type that a declaration inside the method says, with type arguments in place of type parameters.</summary>
    private MirType ToMirType(ITypeSymbol type) => _symbols.ToMirType(_arguments.Apply(type));

    private MirType TypeOf(IOperation operation)
    {
        if (_receiver is not null && operation is IInstanceReferenceOperation { Type.TypeKind: TypeKind.Interface })
        {
            return _symbols.ToMirType(_receiver);
        }

        if (TypeOfElement(operation) is { } element)
        {
            return element;
        }

        switch (operation)
        {
            // The official compiler does not always know what is in a tuple.
            case ILocalReferenceOperation { Local: var local, Type: var declared } when SmallTypes.IsTuple(declared) && (_variables.TryGetValue(local, out var variable) ? TypeOf(Variable(variable)) : FutureTypeOf(local, operation)) is { } actual:
                return actual;
            case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ImplicitReceiver, Type: var changed } when SmallTypes.IsTuple(changed) && TypeOf(_initialized) is { } actual:
                return actual;
            case IWithOperation { Operand: var original }:
                return TypeOf(original);
            case ITupleOperation tuple when TypeOfTuple(tuple) is { } inferred:
                return _symbols.ToMirType(inferred);
        }

        var type = InterfaceObjects.FindUpcast(operation) is { } upcast ? _symbols.ToMirType(InterfaceOf(upcast))
            : ToMirType((operation.Type ?? throw Unexpected($"{operation.Kind} without a type")).WithNullableAnnotation(NullableAnnotation.None));
        return type is { IsReleased: true, IsNullable: false } && CanBeNull(operation) ? MirType.Nullable(type) : type;
    }

    /// <summary>
    /// Whether the declaration of an owner or a string says that it can be null. The operation itself says what the official compiler
    /// concludes, which is not always right.
    /// </summary>
    private bool CanBeNull(IOperation owner) => owner switch
    {
        { ConstantValue.HasValue: true } => NullTest.IsNull(owner),
        IDefaultValueOperation => true, // Of a type parameter that stands for an object. Otherwise it is a constant.
        ILocalReferenceOperation { Local: var local } => (_variables.TryGetValue(local, out var variable) ? TypeOf(Variable(variable)) : FutureTypeOf(local, owner)) is { IsNullable: true },
        IParameterReferenceOperation { Parameter.Type: var type } => IsNullable(type),
        IFieldReferenceOperation { Field.Type: var type } => TypeOfElement(owner)?.IsNullable ?? IsNullable(type),
        IArrayElementReferenceOperation { ArrayReference.Type: IArrayTypeSymbol array } => IsNullable(array.ElementType),
        _ when PropertyUse.Of(owner) is { Property.Type: var type } => IsNullable(type),
        IConditionalAccessOperation => true,
        IInvocationOperation { TargetMethod: var method } => PlatformMethods.Find(method) is null or PlatformMethod.FindVariable && IsNullable(method.ReturnType),
        IBinaryOperation { OperatorMethod.ReturnType: var type } => IsNullable(type),
        IUnaryOperation { OperatorMethod.ReturnType: var type } => IsNullable(type),
        IConditionalOperation { WhenFalse: { } whenFalse } conditional => CanBeNull(conditional.WhenTrue) || CanBeNull(whenFalse),
        ICoalesceOperation coalesce => CanBeNull(coalesce.WhenNull),
        ISwitchExpressionOperation @switch => @switch.Arms.Any(a => CanBeNull(a.Value)),
        ISimpleAssignmentOperation assignment => TypeOf(assignment.Target).IsNullable,
        ICompoundAssignmentOperation assignment => TextOperands.Find(assignment) is null && TypeOf(assignment.Target).IsNullable,
        IConversionOperation conversion => CanBeNull(conversion.Operand),
        _ => false,
    };

    /// <summary>
    /// The type of a variable that is not declared yet. The condition of a conditional expression can declare a variable that
    /// a branch gives, and so can the pattern of an arm. The type of the whole expression is needed before they are lowered.
    /// </summary>
    private MirType? FutureTypeOf(ILocalSymbol local, IOperation use)
    {
        var root = use;
        while (root.Parent is { } parent)
        {
            root = parent;
        }

        if (root.DescendantsAndSelf().FirstOrDefault(o => PatternForms.VariableOf(o) is { } declared && SymbolEqualityComparer.Default.Equals(declared, local)) is { } pattern)
        {
            return TypeOfVariable(pattern);
        }

        return root.DescendantsAndSelf()
            .OfType<IArgumentOperation>()
            .Where(a => a.Value is IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var declared } } && SymbolEqualityComparer.Default.Equals(declared, local))
            .Select(a => DeclaredTypeOf((IDeclarationExpressionOperation)a.Value, local, OutTypeOf(a)))
            .SingleOrDefault();
    }

    /// <param name="type">As a declaration inside the method says it.</param>
    private bool IsNullable(ITypeSymbol type) => SubsetTypes.CanBeNull(_arguments.Apply(type));

    /// <param name="value">What the local gets in its declaration, if anything.</param>
    private MirType TypeOf(ILocalSymbol local, IOperation? value)
    {
        // For the official compiler, every owner declared with var can be null. Here its value decides.
        bool isInferred = local.DeclaringSyntaxReferences[0].GetSyntax() is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type: var type } }
            && (type is RefTypeSyntax reference ? reference.Type : type).IsVar;
        return isInferred && value is not null ? TypeOf(value) : ToMirType(local.Type);
    }

    private MirType ToMirType(ITypeSymbol type, RefKind kind) => kind switch
    {
        RefKind.None => ToMirType(type),
        RefKind.Ref or RefKind.Out => MirType.Reference(ToMirType(type), isExclusive: true),
        RefKind.In => MirType.Reference(ToMirType(type), isExclusive: false),
        _ => throw Unexpected($"reference kind {kind}"),
    };

    /// <summary>The type of a place that this method created. Null only after a reported error.</summary>
    private MirType? TypeOf(Place place)
    {
        MirType? type = _locals[place.Root.Index].Type;
        foreach (var projection in place.Path)
        {
            type = projection is MirProjection.As { Class: var known } ? MirType.Owner(known)
                : projection is MirProjection.Field field && type is { Kind: MirTypeKind.Struct or MirTypeKind.Owner or MirTypeKind.Shared }
                ? _symbols.Classes[type.Class.Index].Fields[field.Id.Index].Type
                : type == MirType.String ? MirType.Char : type?.Element;
        }

        return type;
    }

    private LocalId NewLocal(MirType type, MirLocalKind kind, string? name, bool isScoped = false)
    {
        var id = new LocalId(_locals.Count);
        _locals.Add(new MirLocal(id, type, kind, name, isScoped));
        return id;
    }

    /// <summary>A local whose scope ends with the current one.</summary>
    /// <param name="isForMethod">
    /// Whether the scope is the whole method instead. A return before the declaration ends it too, so
    /// <see cref="BuildReachableBlocks"/> does that for every return.
    /// </param>
    private LocalId NewVariable(MirType type, MirLocalKind kind, string? name, bool isScoped = false, bool isForMethod = false)
    {
        var local = NewLocal(type, kind, name, isScoped);
        if (_symbols.IsReleased(type) || (type.IsReference && kind == MirLocalKind.Parameter))
        {
            (isForMethod ? _untilReturn : _scopes[^1]).Add(local);
        }

        return local;
    }

    private LocalId DeclareVariable(ISymbol symbol, MirType type, MirLocalKind kind, bool isScoped = false, bool isForMethod = false)
    {
        var local = NewVariable(type, kind, symbol.Name, isScoped, isForMethod);
        _variables.Add(symbol, local);
        return local;
    }

    /// <summary>Ends all scopes from the innermost down to the given depth on the current path, without closing them.</summary>
    private void EndScopes(int downTo, int? count = null)
    {
        for (int scope = (count ?? _scopes.Count) - 1; scope >= downTo; scope--)
        {
            for (int i = _scopes[scope].Count - 1; i >= 0; i--)
            {
                End(_scopes[scope][i]);
            }
        }
    }

    /// <summary>Lowers something with a scope of its own.</summary>
    private void InScope(Action lower)
    {
        _scopes.Add([]);
        lower();
        EndScopes(downTo: _scopes.Count - 1);
        _scopes.RemoveAt(_scopes.Count - 1);
    }

    /// <summary>The variables of <c>using</c>, whose objects are closed at the end of their scope, and where they are declared.</summary>
    private readonly Dictionary<LocalId, SourceSpan?> _closed = [];

    private void End(LocalId local)
    {
        Dispose(local);
        _current.Statements.Add(_closed.TryGetValue(local, out var span) ? new MirStatement.Close(local, span) : new MirStatement.StorageDead(local));
    }

    private Place NewTemporary(MirType type) => new(NewLocal(type, MirLocalKind.Temporary, name: null));

    private BlockBuilder NewBlock()
    {
        var block = new BlockBuilder(new BlockId(_blocks.Count));
        _blocks.Add(block);
        return block;
    }

    private void Terminate(MirTerminator terminator)
    {
        if (_current.Terminator is not null)
        {
            throw new InvalidOperationException($"Block {_current.Id} is already terminated.");
        }

        _current.Terminator = terminator;
    }

    private void GoTo(BlockBuilder block) => Terminate(new MirTerminator.Goto(block.Id));

    private void Assign(Place destination, MirRvalue value, SourceSpan? span = null) =>
        _current.Statements.Add(new MirStatement.Assign(destination, value, span));

    private MirOperand Evaluate(MirType type, MirRvalue value, SourceSpan? span = null)
    {
        var temporary = NewTemporary(type);
        Assign(temporary, value, span);
        return Read(temporary, type);
    }

    /// <summary>Reading an owner, something with strings in a temporary, or a temporary reference consumes it.</summary>
    private MirOperand Read(Place place, MirType type) =>
        _symbols.IsCopied(type) ? new MirOperand.Copy(place) : new MirOperand.Move(place.Root);

    private SourceSpan? SpanOf(IOperation operation) => _sink.ToSpan(operation.Syntax.GetLocation());

    private void Report(string code, string message, IOperation operation) => _sink.Error(code, message, operation.Syntax.GetLocation());

    private ImmutableArray<MirBlock> BuildReachableBlocks()
    {
        var reachable = new bool[_blocks.Count];
        var pending = new Stack<int>([0]);
        reachable[0] = true;
        while (pending.TryPop(out int index))
        {
            if (_blocks[index].Terminator is not { } terminator)
            {
                // Reported instead of guessing what the official compiler knows about this method.
                _sink.Unsupported($"the way in which the end of '{_method.Name}' is unreachable; make the last case 'default' or '_', or write a 'throw' at the end", _method.OriginalDefinition.Locations[0]);
                terminator = _blocks[index].Terminator = new MirTerminator.Return();
            }

            foreach (var successor in terminator.Successors)
            {
                if (!reachable[successor.Index])
                {
                    reachable[successor.Index] = true;
                    pending.Push(successor.Index);
                }
            }
        }

        if (_usesOfMatched.Count > 0 && !_sink.HasErrors)
        {
            CheckMatched(reachable);
        }

        foreach (var block in _blocks.Where(b => b.Terminator is MirTerminator.Return))
        {
            block.Statements.AddRange(_untilReturn.AsEnumerable().Reverse().Select(l => new MirStatement.StorageDead(l)));
        }

        var renumbered = new BlockId[_blocks.Count];
        int next = 0;
        for (int i = 0; i < renumbered.Length; i++)
        {
            renumbered[i] = new BlockId(reachable[i] ? next++ : -1);
        }

        BlockId Map(BlockId id) => renumbered[id.Index];
        return [.. _blocks.Where(b => reachable[b.Id.Index]).Select(b => new MirBlock(
            [.. b.Statements],
            b.Terminator switch
            {
                MirTerminator.Goto g => new MirTerminator.Goto(Map(g.Target)),
                MirTerminator.CondBranch c => c with { IfTrue = Map(c.IfTrue), IfFalse = Map(c.IfFalse) },
                MirTerminator.Call c => c with { Next = Map(c.Next) },
                MirTerminator.Return or MirTerminator.Fail => b.Terminator,
                _ => throw new InvalidOperationException("Unknown terminator."),
            }))];
    }

    private sealed class BlockBuilder(BlockId id)
    {
        public BlockId Id { get; } = id;

        public List<MirStatement> Statements { get; } = [];

        public MirTerminator? Terminator { get; set; }
    }

    /// <param name="Continue">Null for a switch.</param>
    /// <param name="ScopeCount">The number of scopes that stay open after the jump.</param>
    /// <param name="ContinueScopeCount">The same for <c>continue</c>, if it is another: an iterator stays open, see ADR-0053.</param>
    private readonly record struct JumpTarget(BlockBuilder Break, BlockBuilder? Continue, int ScopeCount, int? ContinueScopeCount = null);
}
