using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What happens to one method of MIR, see ADR-0021.</summary>
internal enum InstanceUse
{
    /// <summary>A part of the native program.</summary>
    Native,

    /// <summary>Only checked, because nothing in the native program needs it.</summary>
    Checked,

    /// <summary>Only called by methods that are only checked. Its own code is checked elsewhere, so it needs none.</summary>
    Signature,
}

/// <summary>One method as MIR has it.</summary>
/// <param name="Method">With type arguments, not type parameters, except those that stand for themselves.</param>
/// <param name="LendsExclusively">
/// For a method that lends an object: whether the caller can change it. The two are lowered separately, see ADR-0025.
/// </param>
/// <param name="Receiver">
/// For a method of an interface: the type of <c>this</c>, see <see cref="ProgramSymbols.GetDeclaration"/>. If that is an interface and the
/// method is <see cref="InstanceUse.Native"/>, it calls the one of the class of its object, see ADR-0051.
/// </param>
internal readonly record struct MethodInstance(IMethodSymbol Method, bool LendsExclusively, InstanceUse Use, ITypeSymbol? Receiver = null);

/// <summary>
/// MIR identifiers of the types, fields and methods of one validated program. A generic type or method gets one
/// identifier for each combination of type arguments, when something first uses it, and a method that lends an object
/// one for each kind of access. Every generic method also has an instance that is only checked, in which each type
/// parameter without a constraint stands for itself, as a class without members.
/// </summary>
internal sealed class ProgramSymbols
{
    /// <summary>
    /// A method can call itself with ever larger types, which C# only instantiates when it gets there. The limit holds for the
    /// native program, and for each generic method that is only checked.
    /// </summary>
    public const int MaxInstances = 1_000;

    /// <summary>
    /// How many types one type can consist of, counting each time that it names one. Types that double at each step get too
    /// large for the memory long before there are too many of them. All instances together can consist of <see cref="MaxInstances"/>
    /// times as many, which must fit into the memory as well.
    /// </summary>
    public const int MaxTypeSize = 1_000;

    private readonly Compilation _compilation;

    /// <summary>The files that messages of the running program name, see ADR-0046.</summary>
    public ImmutableArray<MirSourceFile> Files { get; init; } = [];
    private readonly Dictionary<ISymbol, MethodBody> _bodies;
    private readonly CapturedParameters _captured;
    private readonly Dictionary<ITypeSymbol, ClassId> _classIds = new(InstanceComparer.Instance);
    private readonly List<MirClass> _classes = [];

    /// <summary>The type of each class, in the same order.</summary>
    private readonly List<ITypeSymbol> _classTypes = [];
    private readonly Dictionary<ClassId, int> _sizes = [];

    /// <summary>The types whose fields are known but not counted. A struct can be a part of one that is not complete yet.</summary>
    private readonly List<ClassId> _uncounted = [];

    /// <summary>How many types are not complete, because their fields are being looked at.</summary>
    private int _incomplete;

    /// <summary>The structs with a string in a field, at any depth.</summary>
    private readonly HashSet<ClassId> _sharedStructs = [];

    /// <summary>The structs and unions with an object or array, at any depth. None of them is in <see cref="_sharedStructs"/>.</summary>
    private readonly HashSet<ClassId> _movedStructs = [];
    private readonly List<INamedTypeSymbol> _largeTypes = [];
    private readonly Dictionary<IMethodSymbol, MethodId> _methodIds = new(InstanceComparer.Instance);
    private readonly Dictionary<IMethodSymbol, MethodId> _exclusiveIds = new(InstanceComparer.Instance);
    private readonly List<MethodInstance> _methods = [];

    /// <summary>The methods of interfaces, by the type parameter or the type for values on which they are called.</summary>
    private readonly Dictionary<ITypeSymbol, Dictionary<IMethodSymbol, MethodId>> _declarations = new(InstanceComparer.Instance);
    private readonly Dictionary<IMethodSymbol, MethodId> _interfaceCode = new(InstanceComparer.Instance);

    /// <summary>The generic methods of which something uses the version that lends exclusively.</summary>
    private readonly HashSet<IMethodSymbol> _lentExclusively = new(SymbolEqualityComparer.Default);
    private int _instances;
    private (int Methods, int Classes)? _native;

    public ProgramSymbols(Compilation compilation, IReadOnlyCollection<INamedTypeSymbol> types, IReadOnlyCollection<MethodBody> bodies)
    {
        _compilation = compilation;
        _bodies = bodies.ToDictionary(b => (ISymbol)b.Symbol, SymbolEqualityComparer.Default);
        _captured = new CapturedParameters(bodies);
        Effects = new ProgramEffects(compilation, bodies);
        IsWithinLimits(() =>
        {
            // In source order, whether or not something uses them.
            foreach (var type in types.Where(t => t is { IsGenericType: false, IsStatic: false, TypeKind: not (TypeKind.Enum or TypeKind.Interface) }))
            {
                ToMirType(type);
            }

            foreach (var body in bodies.Where(b => !MethodEffects.IsDeclaration(b.Symbol) && !SubsetTypes.IsGeneric(b.Symbol)))
            {
                GetMethod(body.Symbol);
            }
        });
    }

    public ProgramEffects Effects { get; }

    public ImmutableArray<MirClass> Classes => [.. _classes];

    /// <summary>How many of the first methods and classes belong to the native program.</summary>
    public (int Methods, int Classes) Native => _native ?? (_methods.Count, _classes.Count);

    /// <summary>The first classes, with only those behind an interface that the native program puts there. Known after <see cref="AddCheckedMethods"/>.</summary>
    public ImmutableArray<MirClass> NativeClasses { get; private set; }

    /// <summary>The classes that patterns look for behind an interface, and where.</summary>
    private readonly List<(ClassId Interface, ITypeSymbol Type, MethodId Method, SourceSpan? Span)> _tests = [];

    /// <summary>Objects of a class can be behind an interface.</summary>
    public void AddImplementer(ClassId @interface, ClassId type)
    {
        var known = _classes[@interface.Index].Implementers!.Value;
        if (!known.Contains(type))
        {
            _classes[@interface.Index] = _classes[@interface.Index] with { Implementers = [.. known.Append(type).OrderBy(i => i.Index)] };
        }
    }

    /// <summary>The classes that can be behind an interface, as far as they are known.</summary>
    public ImmutableArray<(ClassId Id, ITypeSymbol Type)> ImplementersOf(ClassId @interface) =>
        [.. _classes[@interface.Index].Implementers!.Value.Select(i => (i, _classTypes[i.Index]))];

    public void AddTest(ClassId @interface, ITypeSymbol type, MethodId method, SourceSpan? span) => _tests.Add((@interface, type, method, span));

    /// <summary>
    /// The patterns that look for a class of which the program puts another version behind the same interface, one that differs in what
    /// can be null in its type arguments. .NET does not see this difference, so there the pattern would match both.
    /// </summary>
    public IEnumerable<CompilerDiagnostic> FindConfusedPatterns() =>
        from test in _tests
        let other = ImplementersOf(test.Interface).Select(i => i.Type)
            .FirstOrDefault(t => SymbolEqualityComparer.Default.Equals(t, test.Type) && !InstanceComparer.Instance.Equals(t, test.Type))
        where other is not null
        select new CompilerDiagnostic(
            DiagnosticCodes.MayBeNull,
            IR.DiagnosticSeverity.Error,
            $"this pattern would also find a '{NameOf(other)}', because '?' in a type argument makes no difference when the program runs; use the same '?' for all of them",
            test.Span) { Method = test.Method };

    /// <summary>What the program has more of than supported, or null. Everything that was lowered is then useless.</summary>
    public string? ExceededLimit { get; private set; }

    /// <summary>Whether the program has more of something than supported. Not everything is lowered then.</summary>
    public bool IsTooComplex => ExceededLimit is not null || _largeTypes.Count > 0;

    /// <inheritdoc cref="SharedValues.IsShared"/>
    public bool IsShared(MirType type) => type.IsText || (type.Kind == MirTypeKind.Struct && _sharedStructs.Contains(type.Class));

    /// <inheritdoc cref="SharedValues.IsReleased"/>
    public bool IsReleased(MirType type) => type.IsOwner || IsShared(type) || IsMovedStruct(type);

    /// <inheritdoc cref="SharedValues.IsMovedStruct"/>
    public bool IsMovedStruct(MirType type) => type.Kind == MirTypeKind.Struct && _movedStructs.Contains(type.Class);

    /// <inheritdoc cref="SharedValues.IsCopied"/>
    public bool IsCopied(MirType type) => type.IsCopy && !IsReleased(type);

    /// <summary>The method of the program that is only checked and is being lowered, or null.</summary>
    public IMethodSymbol? CheckedMethod { get; private set; }

    /// <summary>
    /// The types with more fields than supported, counting those of structs inside them. Nested generic structs grow so
    /// fast that a short program can exceed every limit of the runtime.
    /// </summary>
    public IReadOnlyList<INamedTypeSymbol> LargeTypes => _largeTypes;

    /// <summary>Every method found so far. Lowering a method can add more.</summary>
    public IReadOnlyList<MethodInstance> Methods => _methods;

    /// <param name="method">One of <see cref="Methods"/>.</param>
    public MethodBody BodyOf(IMethodSymbol method) => FindBody(method) ?? throw new InvalidOperationException($"No body for '{method}'.");

    /// <summary>Whether a constructor has code, of which there is some for every class of the library.</summary>
    public bool HasBody(IMethodSymbol constructor) => FindBody(Implementation(constructor)) is not null;

    /// <summary>
    /// Does something that can find new types and methods. If they exceed a limit, it stops there and returns false, see
    /// <see cref="ExceededLimit"/>. It does nothing after that, and nothing after a type with too many fields: comparing two
    /// values of it needs an instruction for each of them.
    /// </summary>
    public bool IsWithinLimits(Action action)
    {
        if (IsTooComplex)
        {
            return false;
        }

        try
        {
            action();
            return true;
        }
        catch (LimitException exception)
        {
            ExceededLimit = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// Counts from zero again for a method that is not a part of the native program. So other generic methods do not use up
    /// what this one can use.
    /// </summary>
    public void StartChecking(IMethodSymbol method)
    {
        CheckedMethod = StandardLibrary.Contains(method) ? null : method.OriginalDefinition;
        _instances = 0;
    }

    public static FieldId GetField(IFieldSymbol field) =>
        new(SubsetTypes.InstanceFields(field.ContainingType.OriginalDefinition).TakeWhile(f => !SymbolEqualityComparer.Default.Equals(f, field.OriginalDefinition)).Count());

    /// <inheritdoc cref="CapturedParameters.Of"/>
    /// <param name="type">With type arguments, which the parameters then have as well.</param>
    public IEnumerable<IParameterSymbol> KeptBy(INamedTypeSymbol type) => _captured.Of(type) is not [{ ContainingSymbol: IMethodSymbol constructor }, ..] kept ? []
        : MemberOf(type, constructor).Parameters is var parameters ? kept.Select(p => parameters[p.Ordinal]) : [];

    /// <summary>The field in which a class keeps a parameter of its primary constructor.</summary>
    public FieldId GetField(IParameterSymbol parameter) =>
        new(SubsetTypes.InstanceFields(parameter.ContainingType.OriginalDefinition).Count() + _captured.Of(parameter.ContainingType).IndexOf(parameter.OriginalDefinition, 0, SymbolEqualityComparer.Default));

    /// <param name="method">With type arguments, not type parameters.</param>
    /// <param name="lendsExclusively">For a method that lends an object: whether the caller wants to change it.</param>
    public MethodId GetMethod(IMethodSymbol method, bool lendsExclusively = false)
    {
        method = Implementation(method);
        lendsExclusively = LendsExclusively(method, lendsExclusively);
        var ids = lendsExclusively ? _exclusiveIds : _methodIds;
        if (ids.TryGetValue(method, out var id))
        {
            return id;
        }

        bool isGeneric = SubsetTypes.IsGeneric(method);
        if (isGeneric)
        {
            // The number of calls in generic code that is only checked is finite.
            CheckLimits(SubsetTypes.TypeArgumentsAround(method).AddRange(method.TypeArguments), isCounted: _native is null);
        }

        id = new MethodId(_methods.Count);
        ids.Add(method, id);
        bool isOwnCode = !isGeneric || StandsForItself(method);
        _methods.Add(new MethodInstance(method, lendsExclusively, _native is null ? InstanceUse.Native
            : isOwnCode && !StandardLibrary.Contains(method) ? InstanceUse.Checked
            : InstanceUse.Signature));

        if (isGeneric && lendsExclusively && !StandardLibrary.Contains(method) && _lentExclusively.Add(method.OriginalDefinition) && _native is not null)
        {
            GetMethod(WithItself(method.OriginalDefinition), lendsExclusively: true);
        }

        return id;
    }

    /// <summary>
    /// What a call of an interface method calls: the method of the type that implements it, or the declaration itself if the type is
    /// not known, in generic code that is only checked and for an object behind an interface.
    /// </summary>
    /// <param name="method">With type arguments, not type parameters, except those that stand for themselves.</param>
    /// <param name="receiver">The type of the object or struct.</param>
    public static IMethodSymbol FindImplementation(IMethodSymbol method, ITypeSymbol receiver)
    {
        if (receiver is ITypeParameterSymbol or { TypeKind: TypeKind.Interface } || StandardLibrary.IsAnyValue(receiver))
        {
            return method;
        }

        var found = receiver.FindImplementationForInterfaceMember(method) as IMethodSymbol
            ?? throw new InvalidOperationException($"'{receiver}' does not implement '{method}'.");
        return MethodEffects.IsDeclaration(found) ? method : MemberOf((INamedTypeSymbol)receiver, found);
    }

    /// <summary>
    /// The method of an interface for one type of <c>this</c>. For a type that has no method of its own, it is the code in the interface, see
    /// ADR-0047. For the interface itself, <see cref="MethodLowerer.LowerDispatch"/> makes its code. Otherwise it has no code, and no native
    /// program calls it.
    /// </summary>
    /// <param name="receiver">The type, a type parameter that stands for itself, the type that stands for the ones for values, or the interface.</param>
    public MethodId GetDeclaration(IMethodSymbol method, ITypeSymbol receiver)
    {
        if (!_declarations.TryGetValue(receiver, out var ids))
        {
            _declarations.Add(receiver, ids = new(InstanceComparer.Instance));
        }

        if (!ids.TryGetValue(method, out var id))
        {
            id = new MethodId(_methods.Count);
            ids.Add(method, id);
            bool hasCode = receiver.TypeKind == TypeKind.Interface || (!method.IsAbstract && receiver is not ITypeParameterSymbol && !StandardLibrary.IsAnyValue(receiver));
            _methods.Add(new MethodInstance(method, LendsExclusively: false, _native is null && hasCode ? InstanceUse.Native : InstanceUse.Signature, receiver));
        }

        return id;
    }

    /// <summary>
    /// The code of a method in an interface with the interface itself as the type of <c>this</c>. It is only checked: a native program has
    /// one for each type that uses it.
    /// </summary>
    public MethodId GetInterfaceCode(IMethodSymbol method)
    {
        if (!_interfaceCode.TryGetValue(method, out var id))
        {
            _interfaceCode.Add(method, id = new MethodId(_methods.Count));
            _methods.Add(new MethodInstance(method, LendsExclusively: false, InstanceUse.Checked, method.ContainingType));
        }

        return id;
    }

    /// <inheritdoc cref="MethodEffects.LendsExclusively"/>
    public bool LendsExclusively(IMethodSymbol method, bool isAsked) => Effects.Find(method) is { } effects && effects.LendsExclusively(isAsked);

    /// <summary>Whether a method has a version that lends exclusively and one that lends shared.</summary>
    public bool HasBothWaysOfLending(IMethodSymbol method) => LendsExclusively(method, isAsked: true) && !LendsExclusively(method, isAsked: false);

    /// <summary>
    /// Adds the instance of every generic method that decides whether its code is valid, after everything that the native
    /// program needs. So the verdict about a generic method does not depend on what uses it, see ADR-0021.
    /// </summary>
    public void AddCheckedMethods()
    {
        _native = (_methods.Count, _classes.Count);
        NativeClasses = [.. _classes];
        foreach (var definition in _bodies.Values.Select(b => b.Symbol).Where(m => SubsetTypes.IsGeneric(m) && !MethodEffects.IsDeclaration(m)).OrderBy(m => m.Locations[0].SourceSpan.Start))
        {
            var method = WithItself(definition);
            GetMethod(method);
            if (_lentExclusively.Contains(definition))
            {
                GetMethod(method, lendsExclusively: true);
            }
        }

        foreach (var definition in _bodies.Values.Where(b => b.Body is not null && MethodEffects.IsDeclaration(b.Symbol)).Select(b => b.Symbol).OrderBy(m => m.Locations[0].SourceSpan.Start))
        {
            GetInterfaceCode(WithItself(definition));
        }
    }

    /// <summary>
    /// Whether the errors in a method are those of its generic code. Any other instance can only have errors that this one
    /// has as well.
    /// </summary>
    public bool StandsForItself(IMethodSymbol method) =>
        InstanceComparer.Instance.Equals(method, WithItself(method.OriginalDefinition));

    /// <summary>
    /// The instance in which each type parameter without a constraint stands for itself. For the others there is one type, which
    /// the source cannot name. Code can only copy their values, so the type itself does not matter.
    /// </summary>
    private IMethodSymbol WithItself(IMethodSymbol definition)
    {
        var type = definition.ContainingType;
        var container = type.IsGenericType ? Construct(type, Arguments(type.TypeParameters)) : type;
        var method = definition.MethodKind == MethodKind.LocalFunction ? definition : MemberOf(container, definition);
        return method.IsGenericMethod ? Construct(method, Arguments(method.TypeParameters)) : method;

        IEnumerable<ITypeSymbol> Arguments(ImmutableArray<ITypeParameterSymbol> parameters) =>
            parameters.Select(p => SubsetTypes.IsOwnerParameter(p) ? (ITypeSymbol)p : StandardLibrary.Instance.AnyValue);
    }

    /// <summary>Keeps whether each type argument can be null, which the official compiler otherwise forgets.</summary>
    public static INamedTypeSymbol Construct(INamedTypeSymbol definition, IEnumerable<ITypeSymbol> arguments)
    {
        ImmutableArray<ITypeSymbol> all = [.. arguments];
        return definition.Construct(all, [.. all.Select(a => a.NullableAnnotation)]);
    }

    /// <inheritdoc cref="Construct(INamedTypeSymbol, IEnumerable{ITypeSymbol})"/>
    public static IMethodSymbol Construct(IMethodSymbol definition, IEnumerable<ITypeSymbol> arguments)
    {
        ImmutableArray<ITypeSymbol> all = [.. arguments];
        return definition.Construct(all, [.. all.Select(a => a.NullableAnnotation)]);
    }

    /// <summary>The member of a type with type arguments that corresponds to one of the same type with others.</summary>
    public static T MemberOf<T>(INamedTypeSymbol type, T member)
        where T : class, ISymbol => type.GetMembers(member.Name)
        .OfType<T>()
        .Single(m => SymbolEqualityComparer.Default.Equals(m.OriginalDefinition, member.OriginalDefinition));

    /// <summary>
    /// Whether an object or array of a type can be a certain one or contain it, directly or through others. If this is not
    /// known, it is true: also if there are too many types to look at or a too large one, because each can have a field of a larger
    /// one. In generic code, it is true if it is for any type arguments.
    /// </summary>
    /// <param name="type">With type arguments. A type parameter stands for itself, and can stand for any type.</param>
    /// <param name="owner">The type of the certain one.</param>
    public bool CanContain(ITypeSymbol type, MirType owner)
    {
        var pending = new Stack<ITypeSymbol>([type]);
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        while (pending.TryPop(out var next))
        {
            // Behind an interface can be any object, also of a class that another version of the program adds.
            if (next is ITypeParameterSymbol or { TypeKind: TypeKind.Interface } || visited.Count > MaxInstances || SubsetTypes.IsLargerThan([next], MaxTypeSize) || CanBe(next, owner))
            {
                return true;
            }

            if (visited.Add(next))
            {
                ITypeSymbol[] parts = next is IArrayTypeSymbol array ? [array.ElementType]
                    : [.. SubsetTypes.PartsOf(StandardLibrary.FindClass(next) ?? StandardLibrary.FindStruct(next) ?? (INamedTypeSymbol)next)];
                foreach (var part in parts.Where(SubsetTypes.IsMoved))
                {
                    pending.Push(part);
                }
            }
        }

        return false;

        // Ignores what can be null, and which values an array contains. The result is only used to be careful.
        bool CanBe(ITypeSymbol a, MirType b) => b.Kind switch
        {
            MirTypeKind.Nullable => CanBe(a, b.Element!),
            MirTypeKind.Array => a is IArrayTypeSymbol { ElementType: var element } && CanBeElement(element, b.Element!),
            _ when _classTypes[b.Class.Index] is { TypeKind: TypeKind.Interface } type => a.AllInterfaces.Any(i => AreSame(i, type)),
            _ => AreSame(StandardLibrary.FindClass(a) ?? a, _classTypes[b.Class.Index]),
        };

        bool CanBeElement(ITypeSymbol a, MirType b) =>
            a is ITypeParameterSymbol || IsParameter(b) || (SubsetTypes.IsOwner(a) ? b.IsOwner && CanBe(a, b) : !b.IsOwner);

        bool IsParameter(MirType b) => b.Kind switch
        {
            MirTypeKind.Nullable => IsParameter(b.Element!),
            MirTypeKind.Array => false,
            _ => b.IsOwner && _classTypes[b.Class.Index] is ITypeParameterSymbol or { TypeKind: TypeKind.Interface },
        };

        bool AreSame(ITypeSymbol a, ITypeSymbol b) => (a, b) switch
        {
            (ITypeParameterSymbol, _) or (_, ITypeParameterSymbol) => true,
            ({ IsValueType: true }, { IsValueType: true }) when StandardLibrary.IsAnyValue(a) || StandardLibrary.IsAnyValue(b) => true,
            (IArrayTypeSymbol { ElementType: var x }, IArrayTypeSymbol { ElementType: var y }) => AreSame(x, y),
            (INamedTypeSymbol { IsGenericType: true } x, INamedTypeSymbol y) =>
                SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, y.OriginalDefinition) && x.TypeArguments.Zip(y.TypeArguments).All(p => AreSame(p.First, p.Second)),
            _ => SymbolEqualityComparer.Default.Equals(a, b),
        };
    }

    /// <param name="type">As a declaration says it, see <see cref="SubsetTypes.IsNullableOwner"/>.</param>
    public MirType ToMirType(ITypeSymbol type)
    {
        if (type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            // Tells whether it is an owner or a string. SubsetTypes would look at everything inside the type, again for each level of an array.
            var declared = ToMirType(type.WithNullableAnnotation(NullableAnnotation.None));
            return declared.IsReleased ? MirType.Nullable(declared) : declared;
        }

        switch (type)
        {
            case IArrayTypeSymbol { IsSZArray: true } array:
                return MirType.Array(ToMirType(array.ElementType));
            case INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying }:
                return ToMirType(underlying);
            case ITypeParameterSymbol parameter when SubsetTypes.IsOwnerParameter(parameter):
                return MirType.Owner(GetClassOf(parameter));
        }

        return type.SpecialType switch
        {
            SpecialType.System_Void => MirType.Void,
            SpecialType.System_Boolean => MirType.Bool,
            SpecialType.System_Char => MirType.Char,
            SpecialType.System_SByte => MirType.SByte,
            SpecialType.System_Byte => MirType.Byte,
            SpecialType.System_Int16 => MirType.Int16,
            SpecialType.System_UInt16 => MirType.UInt16,
            SpecialType.System_Int32 => MirType.Int32,
            SpecialType.System_UInt32 => MirType.UInt32,
            SpecialType.System_Int64 => MirType.Int64,
            SpecialType.System_UInt64 => MirType.UInt64,
            SpecialType.System_Single => MirType.Single,
            SpecialType.System_Double => MirType.Double,
            SpecialType.System_String => MirType.String,
            _ when type is INamedTypeSymbol { TypeKind: TypeKind.Struct } @struct && SubsetTypes.IsDeclaredHere(type) => MirType.Struct(GetClass(@struct)),
            _ when type is INamedTypeSymbol { TypeKind: TypeKind.Class } @class && SubsetTypes.IsDeclaredHere(type) => MirType.Owner(GetClass(@class)),
            _ when type is INamedTypeSymbol { TypeKind: TypeKind.Interface } @interface && SubsetTypes.IsDeclaredHere(type) => MirType.Owner(GetClass(@interface)),
            _ when StandardLibrary.FindClass(type) is { } implementation => MirType.Owner(GetClass(implementation)),
            _ when StandardLibrary.FindStruct(type) is { } implementation => MirType.Struct(GetClass(implementation)),
            _ => throw new InvalidOperationException($"Validation should have rejected type {type.ToDisplayString()}."),
        };
    }

    /// <summary>
    /// The type of a local inferred by <c>var</c> is annotated as nullable. Messages can name the type that stands for a type
    /// parameter for values, which has no name in the program.
    /// </summary>
    public static string NameOf(ITypeSymbol type) => string.Concat(type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayParts()
        .Select(p => p.Symbol is ITypeSymbol part && StandardLibrary.IsAnyValue(part) ? "unmanaged" : p.ToString()));

    /// <summary>The method itself, or what the library has for a method of .NET or SafeSharp.Core.</summary>
    public static IMethodSymbol Implementation(IMethodSymbol method) => StandardLibrary.FindTaking(method) ?? StandardLibrary.FindMethod(method) ?? method;

    private MethodBody? FindBody(IMethodSymbol method) => StandardLibrary.Contains(method)
        ? StandardLibrary.Instance.Bodies.FirstOrDefault(b => SymbolEqualityComparer.Default.Equals(b.Symbol, method.OriginalDefinition))
        : _bodies.GetValueOrDefault(method.OriginalDefinition);

    /// <summary>A class without members, for a type parameter that stands for itself.</summary>
    private ClassId GetClassOf(ITypeParameterSymbol parameter)
    {
        if (!_classIds.TryGetValue(parameter, out var id))
        {
            id = new ClassId(_classes.Count);
            _classIds.Add(parameter, id);
            _classTypes.Add(parameter);
            _classes.Add(new MirClass(id, $"{parameter.Name} of {NameOf(parameter.ContainingSymbol)}", [], TypeParameter: parameter.Name));
        }

        return id;

        // No class can have a name with a space.
        static string NameOf(ISymbol container) => container is ITypeSymbol type ? ProgramSymbols.NameOf(type) : container.ToDisplayString();
    }

    private ClassId GetClass(INamedTypeSymbol type)
    {
        if (_classIds.TryGetValue(type, out var id))
        {
            return id;
        }

        if (type.IsGenericType)
        {
            CheckLimits(type.TypeArguments, isCounted: true);
        }

        // Added before its fields are known, because a class can contain itself.
        id = new ClassId(_classes.Count);
        _classIds.Add(type, id);
        _classTypes.Add(type);
        bool isStruct = type.TypeKind == TypeKind.Struct;
        _classes.Add(new MirClass(id, NameOf(type), [], isStruct, IsResource: SubsetTypes.IsResource(type), IsLock: StandardLibrary.IsLock(type), CanBeShared: SubsetTypes.IsShareableResource(type), IsDisposable: SubsetTypes.IsOwnDisposable(type), Implementers: type.TypeKind == TypeKind.Interface ? [] : null));
        _incomplete++;
        MirField[] fields = type.IsUnion
            ? [new MirField("tag", MirType.Int32), .. SubsetTypes.CasesOf(type).Select(c => new MirField(c.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), ToCaseType(c)))] // See ADR-0039. Two can have one name, which is only for messages.
            : [.. SubsetTypes.InstanceFields(type).Select(f => new MirField(NameOfField(f), ToMirType(f.Type))), .. KeptBy(type).Select(p => new MirField(p.Name, ToMirType(p.Type)))];
        _classes[id.Index] = _classes[id.Index] with { Fields = [.. fields] };

        // The property of a case with an object stands for its field, so messages call it like the property.
        string NameOfField(IFieldSymbol field) => field.AssociatedSymbol?.Name
            ?? (SubsetTypes.IsCaseWithObject(type) ? type.GetMembers().OfType<IPropertySymbol>().Single().Name : field.Name);

        // Not from the fields: a struct in one of them may not be complete yet, if a class has this struct in a field.
        if (SubsetTypes.IsMovedStruct(type))
        {
            _movedStructs.Add(id);
        }
        else if (isStruct && fields.Any(f => IsShared(f.Type)))
        {
            _sharedStructs.Add(id);
        }

        _uncounted.Add(id);
        if (--_incomplete == 0)
        {
            foreach (var complete in _uncounted)
            {
                if (SizeOf(complete) > SubsetOperationValidator.MaxFields)
                {
                    _largeTypes.Add((INamedTypeSymbol)_classTypes[complete.Index]);
                }
            }

            _uncounted.Clear();
        }

        return id;
    }

    /// <summary>The field for an object is null while the union has another case, see ADR-0030.</summary>
    private MirType ToCaseType(ITypeSymbol type)
    {
        var content = ToMirType(type);
        return content is { IsOwner: true, IsNullable: false } ? MirType.Nullable(content) : content;
    }

    /// <summary>
    /// How many fields a type has, counting those of the structs inside. One without fields counts as one, because nesting it can still
    /// give types of any size.
    /// </summary>
    private int SizeOf(ClassId id)
    {
        if (!_sizes.TryGetValue(id, out int size))
        {
            long sum = _classes[id.Index].Fields.Sum(f => f.Type.Kind == MirTypeKind.Struct ? (long)SizeOf(f.Type.Class) : 1);
            size = _sizes[id] = (int)Math.Clamp(sum, 1, SubsetOperationValidator.MaxFields + 1);
        }

        return size;
    }

    /// <summary>For a new generic type or method.</summary>
    /// <param name="isCounted">Whether it is one of the instances that <see cref="MaxInstances"/> limits.</param>
    private void CheckLimits(ImmutableArray<ITypeSymbol> arguments, bool isCounted)
    {
        if (isCounted && ++_instances > MaxInstances)
        {
            throw new LimitException($"generic types and methods with more than {MaxInstances} combinations of type arguments");
        }

        if (SubsetTypes.IsLargerThan(arguments, MaxTypeSize))
        {
            throw new LimitException($"a type that consists of more than {MaxTypeSize} types");
        }
    }

    /// <summary>Leaves the method that is being lowered, which could not use a type without its fields.</summary>
    private sealed class LimitException(string what) : Exception(what);
}

/// <summary>The type arguments of one instance of a generic method or of a method of a generic type.</summary>
internal sealed class TypeArguments
{
    private readonly Compilation _compilation;
    private readonly Dictionary<ITypeSymbol, ITypeSymbol> _arguments = new(SymbolEqualityComparer.Default);

    public TypeArguments(Compilation compilation, IMethodSymbol method)
    {
        _compilation = compilation;
        if (method.MethodKind != MethodKind.LocalFunction)
        {
            Add(method.ContainingType.OriginalDefinition.TypeParameters, method.ContainingType.TypeArguments);
        }

        Add(method.OriginalDefinition.TypeParameters, method.TypeArguments);
    }

    public TypeArguments(Compilation compilation, INamedTypeSymbol type)
    {
        _compilation = compilation;
        Add(type.OriginalDefinition.TypeParameters, type.TypeArguments);
    }

    private void Add(ImmutableArray<ITypeParameterSymbol> parameters, ImmutableArray<ITypeSymbol> arguments)
    {
        for (int i = 0; i < parameters.Length; i++)
        {
            _arguments.Add(parameters[i], arguments[i]);
        }
    }

    /// <summary>
    /// Replaces the type parameters in a type that is written inside the method. As in C#, <c>T?</c> is <c>Person?</c> if T
    /// is <c>Person</c>, and <c>int</c> if it is <c>int</c>.
    /// </summary>
    public ITypeSymbol Apply(ITypeSymbol type) => type switch
    {
        _ when _arguments.Count == 0 => type,
        ITypeParameterSymbol => _arguments[type] is { IsValueType: false } argument && type.NullableAnnotation == NullableAnnotation.Annotated
            ? argument.WithNullableAnnotation(NullableAnnotation.Annotated)
            : _arguments[type],
        IArrayTypeSymbol array => ArrayOf(Apply(array.ElementType)).WithNullableAnnotation(type.NullableAnnotation),
        INamedTypeSymbol { IsGenericType: true } named => ProgramSymbols.Construct(named.OriginalDefinition, named.TypeArguments.Select(Apply))
            .WithNullableAnnotation(type.NullableAnnotation),
        _ => type,
    };

    public IMethodSymbol Apply(IMethodSymbol method)
    {
        if (!SubsetTypes.IsGeneric(method))
        {
            return method;
        }

        var member = method.MethodKind == MethodKind.LocalFunction ? method.OriginalDefinition : ProgramSymbols.MemberOf((INamedTypeSymbol)Apply(method.ContainingType), method);
        return method.IsGenericMethod ? ProgramSymbols.Construct(member, method.TypeArguments.Select(Apply)) : member;
    }

    /// <summary>Keeps whether the elements can be null, which decides whether an array of objects is valid.</summary>
    private IArrayTypeSymbol ArrayOf(ITypeSymbol element) => _compilation.CreateArrayTypeSymbol(element, elementNullableAnnotation: element.NullableAnnotation);

    public IPropertySymbol Apply(IPropertySymbol property) => property.ContainingType.IsGenericType
        ? ProgramSymbols.MemberOf((INamedTypeSymbol)Apply(property.ContainingType), property)
        : property;
}
