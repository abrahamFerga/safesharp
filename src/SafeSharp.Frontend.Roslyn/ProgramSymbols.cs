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
    private readonly Dictionary<ISymbol, int> _definitions = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, ClassId> _classIds = [];
    private readonly List<MirClass> _classes = [];
    private readonly Dictionary<ClassId, int> _sizes = [];
    private readonly List<INamedTypeSymbol> _largeTypes = [];
    private readonly Dictionary<(string Key, bool LendsExclusively), MethodId> _methodIds = [];
    private readonly HashSet<MethodId> _placeholders = [];
    private readonly List<MethodInstance> _methods = [];
    private int _instances;
    private int _maxInstances = MaxInstances;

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
    public bool HasTooManyInstances => _instances > _maxInstances;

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
        var key = (KeyOf(method), lendsExclusively);
        if (!_methodIds.TryGetValue(key, out var id))
        {
            id = new MethodId(_methods.Count);
            _methodIds.Add(key, id);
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
    /// Adds the instance with which every generic method is checked, whatever the program does with it, see ADR-0021: with
    /// <see cref="Placeholder"/> for a type parameter that can stand for an owner, and with int for one that only stands
    /// for values, which generic code can only copy. None of them is part of the native program, so they are counted anew,
    /// and only the instances that they need in turn are limited: a program has as many placeholders as definitions.
    /// </summary>
    public void AddPlaceholders()
    {
        _instances = 0;
        _maxInstances = MaxInstances
            + (2 * _bodies.Count)
            + _bodies.Values.Select(b => b.Symbol.ContainingType).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).Count();
        var used = _methods.ToArray();
        var usedForValues = used.Select(m => m.Method.OriginalDefinition).ToHashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var definition in _bodies.Values.Select(b => b.Symbol).OrderBy(m => m.Locations[0].SourceSpan.Start))
        {
            if (!StandsForOwners(definition))
            {
                // With values only, all instances have the same errors.
                if (!usedForValues.Contains(definition))
                {
                    GetMethod(WithPlaceholders(definition));
                }

                continue;
            }

            _placeholders.Add(GetMethod(WithPlaceholders(definition)));
        }
    }

    /// <summary>
    /// Adds the version that lends exclusively of every placeholder of which some instance so far has one. To be called
    /// again after lowering what it adds, which can use more of them.
    /// </summary>
    /// <returns>Whether there were any.</returns>
    public bool AddExclusivePlaceholders()
    {
        int count = _placeholders.Count;
        foreach (var definition in _methods.Where(m => m.LendsExclusively && StandsForOwners(m.Method) && _bodies.ContainsKey(m.Method.OriginalDefinition))
            .Select(m => m.Method.OriginalDefinition)
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)
            .ToArray())
        {
            _placeholders.Add(GetMethod(WithPlaceholders(definition), lendsExclusively: true));
        }

        return _placeholders.Count > count;
    }

    /// <summary>Whether a method is one with which generic code is checked, so that its errors are those of the code.</summary>
    public bool IsPlaceholder(MethodId method) => _placeholders.Contains(method);

    /// <summary>Whether a method or its type has a type parameter that can stand for an owner.</summary>
    public static bool StandsForOwners(IMethodSymbol method) =>
        method.OriginalDefinition.TypeParameters.Concat(method.ContainingType.OriginalDefinition.TypeParameters).Any(SubsetTypes.IsOwnerParameter);

    private IMethodSymbol WithPlaceholders(IMethodSymbol definition)
    {
        var type = definition.ContainingType;
        var container = type.IsGenericType ? Construct(type, [.. type.TypeParameters.Select(ArgumentFor)]) : type;
        var method = MemberOf(container, definition);
        return method.IsGenericMethod ? Construct(method, [.. method.TypeParameters.Select(ArgumentFor)]) : method;

        ITypeSymbol ArgumentFor(ITypeParameterSymbol parameter) =>
            SubsetTypes.IsUnconstrained(parameter) ? Placeholder.Type : _compilation.GetSpecialType(SpecialType.System_Int32);
    }

    /// <summary>Keeps which type arguments can be null, which Roslyn drops unless it is told.</summary>
    public static INamedTypeSymbol Construct(INamedTypeSymbol definition, ImmutableArray<ITypeSymbol> arguments) =>
        definition.OriginalDefinition.Construct(arguments, [.. arguments.Select(a => a.NullableAnnotation)]);

    /// <inheritdoc cref="Construct(INamedTypeSymbol, ImmutableArray{ITypeSymbol})"/>
    /// <param name="method">With the type arguments of its type.</param>
    public static IMethodSymbol Construct(IMethodSymbol method, ImmutableArray<ITypeSymbol> arguments) =>
        method.ConstructedFrom.Construct(arguments, [.. arguments.Select(a => a.NullableAnnotation)]);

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

    /// <summary>Shows whether an owner as a type argument can be null, which makes another instance.</summary>
    public static string NameOfArgument(ITypeSymbol type) => SubsetTypes.IsNullableOwner(type) ? $"{NameOf(type)}?" : NameOf(type);

    /// <summary>
    /// Tells the instances of generic code apart: by definition, type arguments, and whether each owner among these can be
    /// null, also inside of others. Roslyn compares either no annotation or all, and includes those of values.
    /// </summary>
    private string KeyOf(IMethodSymbol method)
    {
        string container = KeyOf(method.ContainingType);
        return $"{container}.{NumberOf(method)}{KeyOf(method.TypeArguments)}";
    }

    /// <summary>Without whether a value of the type itself can be null.</summary>
    private string KeyOf(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => $"[{KeyOfArgument(array.ElementType)}]",
        INamedTypeSymbol named => $"{NumberOf(named)}{KeyOf(named.TypeArguments)}",
        _ => throw new InvalidOperationException($"'{type.ToDisplayString()}' is not part of an instance."),
    };

    private string KeyOf(ImmutableArray<ITypeSymbol> arguments) => arguments.IsEmpty ? "" : $"<{string.Join(',', arguments.Select(KeyOfArgument))}>";

    private string KeyOfArgument(ITypeSymbol type) => SubsetTypes.IsNullableOwner(type) ? $"{KeyOf(type)}?" : KeyOf(type);

    private int NumberOf(ISymbol symbol)
    {
        if (!_definitions.TryGetValue(symbol.OriginalDefinition, out int number))
        {
            _definitions.Add(symbol.OriginalDefinition, number = _definitions.Count);
        }

        return number;
    }

    /// <summary>The method itself, or what the library has for a method of .NET.</summary>
    private static IMethodSymbol Implementation(IMethodSymbol method) => StandardLibrary.FindMethod(method) ?? method;

    private MethodBody? FindBody(IMethodSymbol method) => StandardLibrary.Contains(method)
        ? StandardLibrary.Instance.Bodies.FirstOrDefault(b => SymbolEqualityComparer.Default.Equals(b.Symbol, method.OriginalDefinition))
        : _bodies.GetValueOrDefault(method.OriginalDefinition);

    private ClassId GetClass(INamedTypeSymbol type)
    {
        string key = KeyOf(type);
        if (_classIds.TryGetValue(key, out var id))
        {
            return id;
        }

        // Added before its fields are known, because a class can contain itself.
        id = new ClassId(_classes.Count);
        _classIds.Add(key, id);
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

    /// <summary>
    /// Replaces the type parameters in a type that is written inside the method. <c>T?</c> is the argument with <c>?</c> if
    /// that is an owner, and the argument itself if it is a value, as in C#.
    /// </summary>
    public ITypeSymbol Apply(ITypeSymbol type) => type switch
    {
        _ when _arguments.Count == 0 => type,
        ITypeParameterSymbol { NullableAnnotation: NullableAnnotation.Annotated } when SubsetTypes.IsOwner(_arguments[type]) =>
            _arguments[type].WithNullableAnnotation(NullableAnnotation.Annotated),
        ITypeParameterSymbol => _arguments[type],
        IArrayTypeSymbol array => _symbols.ArrayOf(Apply(array.ElementType)).WithNullableAnnotation(type.NullableAnnotation),
        INamedTypeSymbol { IsGenericType: true } named => ProgramSymbols.Construct(named, [.. named.TypeArguments.Select(Apply)])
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
        return method.IsGenericMethod ? ProgramSymbols.Construct(member, [.. method.TypeArguments.Select(Apply)]) : member;
    }

    public IPropertySymbol Apply(IPropertySymbol property) => property.ContainingType.IsGenericType
        ? ProgramSymbols.MemberOf((INamedTypeSymbol)Apply(property.ContainingType), property)
        : property;
}
