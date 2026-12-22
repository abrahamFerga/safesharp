using System.Collections.Frozen;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The types of .NET that SafeSharp implements itself, see ADR-0023. The official compiler binds a program to the types of
/// .NET, as always. This class finds the implementation of a type or member by its exact signature; what it does not
/// find is not supported. The implementation is a program in the subset that passes the same checks as that of a user.
/// </summary>
internal sealed class StandardLibrary
{
    private const string SourcePrefix = "library/";

    /// <summary>The names of the types, each of which has its own file. Most programs use none of them.</summary>
    private static readonly FrozenSet<string> Names = typeof(StandardLibrary).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith(SourcePrefix, StringComparison.Ordinal))
        .Select(n => Path.GetFileNameWithoutExtension(n))
        .ToFrozenSet();

    private static readonly Lazy<StandardLibrary> Loaded = new(() => new StandardLibrary());

    private readonly IAssemblySymbol _assembly;
    private readonly ImmutableHashSet<ISymbol> _references;
    private readonly Dictionary<string, ISymbol> _public;
    private readonly Dictionary<IMethodSymbol, MirFailure> _failures;

    private StandardLibrary()
    {
        var compilation = CreateCompilation();
        var sink = new DiagnosticSink("SafeSharp.Library");
        var types = new List<INamedTypeSymbol>();
        var bodies = new List<MethodBody>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (!sink.HasErrors && SubsetValidation.Run(compilation, tree, sink) is { } valid)
            {
                types.AddRange(valid.Types);
                bodies.AddRange(valid.Bodies);
            }
        }

        if (sink.HasErrors)
        {
            throw new InvalidOperationException($"The library is invalid:\n{string.Join('\n', sink.ToSorted())}");
        }

        _assembly = compilation.Assembly;
        _references = compilation.SourceModule.ReferencedAssemblySymbols.ToImmutableHashSet<ISymbol>(SymbolEqualityComparer.Default);
        Types = [.. types];
        Bodies = [.. bodies];
        Effects = new MethodEffects(Bodies);
        _public = types
            .Where(t => t.DeclaredAccessibility == Accessibility.Public)
            .SelectMany(t => t.GetMembers().Where(m => m.DeclaredAccessibility == Accessibility.Public).Prepend(t))
            .ToDictionary(SignatureOf);
        _failures = types.Single(t => t.Name == "Failure").GetMembers().OfType<IMethodSymbol>()
            .ToDictionary<IMethodSymbol, IMethodSymbol, MirFailure>(m => m, m => Enum.Parse<MirFailure>(m.Name), SymbolEqualityComparer.Default);
    }

    public static StandardLibrary Instance => Loaded.Value;

    public ImmutableArray<INamedTypeSymbol> Types { get; }

    public ImmutableArray<MethodBody> Bodies { get; }

    public MethodEffects Effects { get; }

    /// <summary>The definitions that programs can use, without the members that they cannot.</summary>
    public IEnumerable<ISymbol> PublicSymbols => _public.Values;

    /// <summary>The implementation of a generic class of .NET with the same type arguments, or null.</summary>
    public static INamedTypeSymbol? FindClass(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsGenericType: true } named ? FindType(named) : null;

    /// <inheritdoc cref="FindClass"/>
    public static INamedTypeSymbol? FindStruct(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Struct, IsGenericType: true } named ? FindType(named) : null;

    /// <summary>The implementation of a method, constructor or accessor of .NET with the same type arguments, or null.</summary>
    public static IMethodSymbol? FindMethod(IMethodSymbol method) =>
        CanHave(method.ContainingType) && !method.IsGenericMethod ? Instance.FindMember(method) : null;

    public static IPropertySymbol? FindProperty(IPropertySymbol property) =>
        CanHave(property.ContainingType)
            && Instance.FindMember(property) is { } found
            && found.GetMethod is null == property.GetMethod is null
            && found.SetMethod is null == property.SetMethod is null
                ? found
                : null;

    /// <summary>The members that a loop over a collection uses. They have no counterpart in .NET.</summary>
    /// <param name="End">All positions are below this number.</param>
    /// <param name="HasItemAt">Null if every position has an element.</param>
    /// <param name="ItemsAt">The values that the loop gives to its variables.</param>
    public sealed record LoopMembers(IMethodSymbol End, IMethodSymbol? HasItemAt, ImmutableArray<IMethodSymbol> ItemsAt);

    /// <param name="type">A result of <see cref="FindClass"/>.</param>
    /// <param name="items">See <see cref="LoopMembers.ItemsAt"/>.</param>
    public static LoopMembers FindLoopMembers(INamedTypeSymbol type, params IEnumerable<string> items)
    {
        return new LoopMembers((Find("get_LoopEnd") ?? Find("get_Count"))!, Find("HasItemAt"), [.. items.Select(i => Find(i)!)]);

        IMethodSymbol? Find(string name) => type.GetMembers(name).OfType<IMethodSymbol>().SingleOrDefault();
    }

    /// <summary>
    /// Why a member does not support the elements of its collection, or null. The type arguments of the class are checked
    /// before.
    /// </summary>
    public static string? RejectElements(IMethodSymbol method)
    {
        if (FindMethod(method) is null)
        {
            return null; // Of the program, or of the library itself.
        }

        var type = method.ContainingType;
        (bool isSupported, string needed) = (type.Name, method.Name) switch
        {
            ("List", "Contains" or "IndexOf" or "LastIndexOf" or "Remove") or ("Stack" or "Queue", "Contains") =>
                (SubsetTypes.CanBeCompared(type.TypeArguments[0]), "numbers, bools, chars, enums or structs of these"),
            ("List", "Sort") => (SubsetTypes.CanBeSorted(type.TypeArguments[0]), "integers, bools, chars or enums"),
            _ => (true, ""),
        };
        return isSupported ? null : $"'{method.ToDisplayString()}', because the elements are not {needed}";
    }

    /// <summary>How a method of the library itself ends the program, or null.</summary>
    public static MirFailure? FindFailure(IMethodSymbol method) =>
        Contains(method) && Instance._failures.TryGetValue(method, out var failure) ? failure : null;

    /// <summary>What the compiler does instead of calling a method of the library itself, or null.</summary>
    public static PlatformMethod? FindIntrinsic(IMethodSymbol method) =>
        Contains(method) && method.ContainingType.Name == "Values" ? Enum.Parse<PlatformMethod>(method.Name) : null;

    /// <summary>Whether the symbol is declared in the library. Nobody can have such a symbol before the library is loaded.</summary>
    public static bool Contains(ISymbol symbol) =>
        Loaded.IsValueCreated && SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, Instance._assembly);

    private static string SignatureOf(ISymbol definition) =>
        DocumentationCommentId.CreateDeclarationId(definition) ?? throw new InvalidOperationException($"'{definition}' has no identifier.");

    /// <summary>Whether it is worth loading the library to look for the type.</summary>
    private static bool CanHave(INamedTypeSymbol? type) =>
        type is not null && Names.Contains(type.Name) && type.ContainingAssembly is not (null or ISourceAssemblySymbol);

    private static INamedTypeSymbol? FindType(INamedTypeSymbol type)
    {
        if (!CanHave(type) || Instance.Find(type.OriginalDefinition) is not INamedTypeSymbol definition)
        {
            return null;
        }

        return definition.IsGenericType
            ? definition.Construct(type.TypeArguments, type.TypeArgumentNullableAnnotations)
            : definition;
    }

    /// <summary>
    /// The text of the library never changes, so a unit test asks the official compiler for its errors. Doing it here would
    /// take most of the time that the library costs.
    /// </summary>
    public static CSharpCompilation CreateCompilation() => CSharpProgram.Create([.. ReadSources().Select(s => CSharpProgram.Parse(s, "library.cs"))])
        .WithOptions(CSharpProgram.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));

    /// <summary>One text for each type, in the order of their names.</summary>
    public static ImmutableArray<SourceText> ReadSources()
    {
        var assembly = typeof(StandardLibrary).Assembly;
        return
        [
            .. Names.Order(StringComparer.Ordinal).Select(name =>
            {
                using var source = assembly.GetManifestResourceStream($"{SourcePrefix}{name}.cs")!;
                return SourceText.From(source);
            }),
        ];
    }

    private T? FindMember<T>(T member)
        where T : class, ISymbol =>
        Find(member.OriginalDefinition) is T definition && FindType(member.ContainingType) is { } container
            ? ProgramSymbols.MemberOf(container, definition)
            : null;

    /// <summary>
    /// The identifier contains the types of all parameters. The type must come from the assemblies that the library is
    /// compiled against, or else its type arguments would not be the same symbols.
    /// </summary>
    private ISymbol? Find(ISymbol definition) =>
        _references.Contains(definition.ContainingAssembly) ? _public.GetValueOrDefault(SignatureOf(definition)) : null;
}
