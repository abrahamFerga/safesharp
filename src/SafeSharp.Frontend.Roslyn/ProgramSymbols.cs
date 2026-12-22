using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>One method as MIR has it.</summary>
/// <param name="Method">With type arguments, not type parameters.</param>
/// <param name="LendsExclusively">
/// For a method that lends an object: whether the caller can change it. The two are lowered separately, see ADR-0025.
/// </param>
internal readonly record struct MethodInstance(IMethodSymbol Method, bool LendsExclusively);

/// <summary>
/// MIR identifiers of the types, fields and methods of one validated program. A generic type or method gets one
/// identifier for each combination of type arguments, when something first uses it, and a method that lends an object
/// one for each kind of access.
/// </summary>
internal sealed class ProgramSymbols
{
    /// <summary>A method can call itself with ever larger types, which C# only instantiates when it gets there.</summary>
    public const int MaxInstances = 1_000;

    private readonly Compilation _compilation;
    private readonly Dictionary<ISymbol, MethodBody> _bodies;
    private readonly Dictionary<ITypeSymbol, ClassId> _classIds = new(SymbolEqualityComparer.Default);
    private readonly List<MirClass> _classes = [];
    private readonly Dictionary<ClassId, int> _sizes = [];
    private readonly List<INamedTypeSymbol> _largeTypes = [];
    private readonly Dictionary<IMethodSymbol, MethodId> _methodIds = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IMethodSymbol, MethodId> _exclusiveIds = new(SymbolEqualityComparer.Default);
    private readonly List<MethodInstance> _methods = [];
    private int _instances;

    public ProgramSymbols(Compilation compilation, IReadOnlyCollection<INamedTypeSymbol> types, IReadOnlyCollection<MethodBody> bodies)
    {
        _compilation = compilation;
        _bodies = bodies.ToDictionary(b => (ISymbol)b.Symbol, SymbolEqualityComparer.Default);
        Effects = new MethodEffects(bodies);
        // In source order, whether or not something uses them.
        foreach (var type in types.Where(t => t is { IsGenericType: false, IsStatic: false, TypeKind: not TypeKind.Enum }))
        {
            ToMirType(type);
        }

        foreach (var body in bodies.Where(b => b.Symbol is { IsGenericMethod: false, ContainingType.IsGenericType: false }))
        {
            GetMethod(body.Symbol);
        }
    }

    public MethodEffects Effects { get; }

    public ImmutableArray<MirClass> Classes => [.. _classes];

    /// <summary>Whether there were more instances than supported. Everything that was lowered is then useless.</summary>
    public bool HasTooManyInstances => _instances > MaxInstances;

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

    public static FieldId GetField(IFieldSymbol field) =>
        new(SubsetTypes.InstanceFields(field.ContainingType.OriginalDefinition).TakeWhile(f => !SymbolEqualityComparer.Default.Equals(f, field.OriginalDefinition)).Count());

    /// <param name="method">With type arguments, not type parameters.</param>
    /// <param name="lendsExclusively">For a method that lends an object: whether the caller wants to change it.</param>
    public MethodId GetMethod(IMethodSymbol method, bool lendsExclusively = false)
    {
        method = Implementation(method);
        lendsExclusively = LendsExclusively(method, lendsExclusively);
        var ids = lendsExclusively ? _exclusiveIds : _methodIds;
        if (!ids.TryGetValue(method, out var id))
        {
            id = new MethodId(_methods.Count);
            ids.Add(method, id);
            if (method.IsGenericMethod || method.ContainingType.IsGenericType)
            {
                _instances++;
            }

            if (!HasTooManyInstances)
            {
                _methods.Add(new MethodInstance(method, lendsExclusively));
            }
        }

        return id;
    }

    /// <summary>
    /// Whether a method lends exclusively, if the caller asks for it. A method that changes its object always does, and one
    /// that only has shared access never does.
    /// </summary>
    public bool LendsExclusively(IMethodSymbol method, bool isAsked) =>
        Effects.Lends(method) && !Effects.LendsOnlyShared(method) && (isAsked || Effects.IsExclusive(method));

    /// <summary>Whether a method has a version that lends exclusively and one that lends shared.</summary>
    public bool HasBothWaysOfLending(IMethodSymbol method) => LendsExclusively(method, isAsked: true) && !LendsExclusively(method, isAsked: false);

    /// <summary>
    /// Adds an instance of every generic method that nothing uses, so that no code of the program remains unchecked. The
    /// choice of type does not matter: code can only copy the values of a type parameter.
    /// </summary>
    public void AddUnusedGenericMethods()
    {
        var used = _methods.Select(m => m.Method.OriginalDefinition).ToHashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        var argument = _compilation.GetSpecialType(SpecialType.System_Int32);
        foreach (var definition in _bodies.Values.Select(b => b.Symbol).Where(m => !used.Contains(m)).OrderBy(m => m.Locations[0].SourceSpan.Start))
        {
            var type = definition.ContainingType;
            var container = type.IsGenericType ? type.Construct([.. type.TypeParameters.Select(_ => argument)]) : type;
            var method = MemberOf(container, definition);
            GetMethod(method.IsGenericMethod ? method.Construct([.. method.TypeParameters.Select(_ => argument)]) : method);
        }
    }

    /// <summary>The member of a type with type arguments that corresponds to one of the same type with others.</summary>
    public static T MemberOf<T>(INamedTypeSymbol type, T member)
        where T : class, ISymbol => type.GetMembers(member.Name)
        .OfType<T>()
        .Single(m => SymbolEqualityComparer.Default.Equals(m.OriginalDefinition, member.OriginalDefinition));

    /// <summary>Keeps whether the elements can be null, which decides whether an array of objects is valid.</summary>
    public ITypeSymbol ArrayOf(ITypeSymbol element) => _compilation.CreateArrayTypeSymbol(element, elementNullableAnnotation: element.NullableAnnotation);

    /// <param name="type">As a declaration says it, see <see cref="SubsetTypes.IsNullableOwner"/>.</param>
    public MirType ToMirType(ITypeSymbol type)
    {
        if (SubsetTypes.IsNullableOwner(type))
        {
            return MirType.Nullable(ToMirType(type.WithNullableAnnotation(NullableAnnotation.None)));
        }

        switch (type)
        {
            case IArrayTypeSymbol { IsSZArray: true } array:
                return MirType.Array(ToMirType(array.ElementType));
            case INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying }:
                return ToMirType(underlying);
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
            _ when StandardLibrary.FindClass(type) is { } implementation => MirType.Owner(GetClass(implementation)),
            _ when StandardLibrary.FindStruct(type) is { } implementation => MirType.Struct(GetClass(implementation)),
            _ => throw new InvalidOperationException($"Validation should have rejected type {type.ToDisplayString()}."),
        };
    }

    /// <summary>The type of a local inferred by <c>var</c> is annotated as nullable.</summary>
    public static string NameOf(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString();

    /// <summary>The method itself, or what the library has for a method of .NET.</summary>
    private static IMethodSymbol Implementation(IMethodSymbol method) => StandardLibrary.FindMethod(method) ?? method;

    private MethodBody? FindBody(IMethodSymbol method) => StandardLibrary.Contains(method)
        ? StandardLibrary.Instance.Bodies.FirstOrDefault(b => SymbolEqualityComparer.Default.Equals(b.Symbol, method.OriginalDefinition))
        : _bodies.GetValueOrDefault(method.OriginalDefinition);

    private ClassId GetClass(INamedTypeSymbol type)
    {
        if (_classIds.TryGetValue(type, out var id))
        {
            return id;
        }

        // Added before its fields are known, because a class can contain itself.
        id = new ClassId(_classes.Count);
        _classIds.Add(type, id);
        bool isStruct = type.TypeKind == TypeKind.Struct;
        _classes.Add(new MirClass(id, NameOf(type), [], isStruct));
        if (type.IsGenericType)
        {
            _instances++;
        }

        if (!HasTooManyInstances)
        {
            MirField[] fields = [.. SubsetTypes.InstanceFields(type).Select(f => new MirField(f.AssociatedSymbol?.Name ?? f.Name, ToMirType(f.Type)))];
            _classes[id.Index] = _classes[id.Index] with { Fields = [.. fields] };
            long size = fields.Sum(f => f.Type.Kind == MirTypeKind.Struct ? (long)_sizes.GetValueOrDefault(f.Type.Class, 1) : 1);

            // A struct without fields counts as one, because nesting it can still give types of any size.
            _sizes[id] = (int)Math.Clamp(size, 1, SubsetOperationValidator.MaxFields + 1);
            if (size > SubsetOperationValidator.MaxFields)
            {
                _largeTypes.Add(type);
            }
        }

        return id;
    }
}

/// <summary>The type arguments of one instance of a generic method or of a method of a generic type.</summary>
internal sealed class TypeArguments
{
    private readonly ProgramSymbols _symbols;
    private readonly Dictionary<ITypeSymbol, ITypeSymbol> _arguments = new(SymbolEqualityComparer.Default);

    public TypeArguments(ProgramSymbols symbols, IMethodSymbol method)
    {
        _symbols = symbols;
        Add(method.ContainingType.OriginalDefinition.TypeParameters, method.ContainingType.TypeArguments);
        Add(method.OriginalDefinition.TypeParameters, method.TypeArguments);

        void Add(ImmutableArray<ITypeParameterSymbol> parameters, ImmutableArray<ITypeSymbol> arguments)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                _arguments.Add(parameters[i], arguments[i]);
            }
        }
    }

    /// <summary>Replaces the type parameters in a type that is written inside the method.</summary>
    public ITypeSymbol Apply(ITypeSymbol type) => type switch
    {
        _ when _arguments.Count == 0 => type,
        ITypeParameterSymbol => _arguments[type],
        IArrayTypeSymbol array => _symbols.ArrayOf(Apply(array.ElementType)).WithNullableAnnotation(type.NullableAnnotation),
        INamedTypeSymbol { IsGenericType: true } named => named.OriginalDefinition
            .Construct([.. named.TypeArguments.Select(Apply)])
            .WithNullableAnnotation(type.NullableAnnotation),
        _ => type,
    };

    public IMethodSymbol Apply(IMethodSymbol method)
    {
        if (method is { IsGenericMethod: false, ContainingType.IsGenericType: false })
        {
            return method;
        }

        var member = ProgramSymbols.MemberOf((INamedTypeSymbol)Apply(method.ContainingType), method);
        return method.IsGenericMethod ? member.Construct([.. method.TypeArguments.Select(Apply)]) : member;
    }

    public IPropertySymbol Apply(IPropertySymbol property) => property.ContainingType.IsGenericType
        ? ProgramSymbols.MemberOf((INamedTypeSymbol)Apply(property.ContainingType), property)
        : property;
}
