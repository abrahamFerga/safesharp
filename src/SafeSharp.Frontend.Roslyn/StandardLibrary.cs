using System.Collections.Frozen;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The types of .NET and SafeSharp.Core that SafeSharp implements itself, see ADR-0023 and ADR-0028. The official compiler binds a program to the types of
/// .NET, as always. This class finds the implementation of a type or member by its exact signature; what it does not
/// find is not supported. The implementation is a program in the subset that passes the same checks as that of a user.
/// </summary>
internal sealed class StandardLibrary
{
    private const string SourcePrefix = "library/";

    /// <summary>No program has this name, see <see cref="CSharpProgram"/>.</summary>
    private const string AssemblyName = "SafeSharp.Library";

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
        var sink = new DiagnosticSink(AssemblyName);
        if (SubsetValidation.Run(compilation, [.. compilation.SyntaxTrees], sink) is not { } valid)
        {
            throw new InvalidOperationException($"The library is invalid:\n{string.Join('\n', sink.ToSorted())}");
        }

        _assembly = compilation.Assembly;
        _references = compilation.SourceModule.ReferencedAssemblySymbols.ToImmutableHashSet<ISymbol>(SymbolEqualityComparer.Default);
        if (!_references.SetEquals(CSharpProgram.Create().SourceModule.ReferencedAssemblySymbols))
        {
            throw new InvalidOperationException("The library and the programs have different symbols for the types of .NET.");
        }

        Types = valid.Types;
        Bodies = valid.Bodies;
        Effects = new ProgramEffects(compilation, Bodies, isLibrary: true);
        _public = Types
            .Where(t => t.DeclaredAccessibility == Accessibility.Public)
            .SelectMany(t => t.GetMembers().Where(m => m.DeclaredAccessibility == Accessibility.Public && !ShowsBox(m) && !IsClose(m)).Prepend(t))
            .ToDictionary(SignatureOfMember);
        AnyValue = Types.Single(t => t.Name == nameof(AnyValue));
        _failures = Types.Single(t => t.Name == "Failure").GetMembers().OfType<IMethodSymbol>()
            .ToDictionary<IMethodSymbol, IMethodSymbol, MirFailure>(m => m, m => Enum.Parse<MirFailure>(m.Name), SymbolEqualityComparer.Default);
    }

    /// <summary>What C# generates for every union, of type <c>object</c>.</summary>
    private static bool ShowsBox(ISymbol member) => member is { ContainingType.IsUnion: true, Name: "Value" or "get_Value" };

    /// <summary>
    /// A program cannot call it, because the object would still be there afterwards, see ADR-0036. The library only declares it to say
    /// that a class is a resource.
    /// </summary>
    private static bool IsClose(ISymbol member) => member.Name == nameof(IDisposable.Dispose) && SubsetTypes.IsResource(member.ContainingType);

    public static StandardLibrary Instance => Loaded.Value;

    public ImmutableArray<INamedTypeSymbol> Types { get; }

    public ImmutableArray<MethodBody> Bodies { get; }

    public ProgramEffects Effects { get; }

    /// <summary>What stands for a type parameter for values, see <see cref="ProgramSymbols"/>.</summary>
    public INamedTypeSymbol AnyValue { get; }

    /// <summary>The definitions that programs can use, without the members that they cannot.</summary>
    public IEnumerable<ISymbol> PublicSymbols => _public.Values;

    /// <summary>The implementation of a class of .NET with the same type arguments, or null.</summary>
    public static INamedTypeSymbol? FindClass(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class } named ? FindType(named) : null;

    /// <inheritdoc cref="FindClass"/>
    public static INamedTypeSymbol? FindStruct(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Struct } named && FindType(named) is { TypeKind: TypeKind.Struct } found ? found : null;

    /// <summary>The implementation of a method, constructor or accessor of .NET with the same type arguments, or null.</summary>
    public static IMethodSymbol? FindMethod(IMethodSymbol method) =>
        FindParser(method) is { } parser ? parser
        : !CanHave(method.ContainingType) ? null
        : method is { ContainingType.Name: "Console", Name: not "ReadLine" } ? null // Without loading the library.
        : IsAppendOfParts(method) ? FindAppend(SpecialType.System_String, method.Name) // Changes and lends the same.
        : method.AssociatedSymbol is IPropertySymbol { IsIndexer: true } indexer // Its accessors have other names in a StringBuilder.
            ? method.MethodKind == MethodKind.PropertyGet ? FindProperty(indexer)?.GetMethod : FindProperty(indexer)?.SetMethod
        : IsExtended(method.ContainingType) ? FindExtension(method)
        : Instance.FindMember(Comparisons.WithoutComparer(method)) is not { } found ? null
        : method.IsGenericMethod ? found.Construct(method.TypeArguments, method.TypeArgumentNullableAnnotations)
        : found;

    /// <summary>The compiler itself implements some members, and the library uses only those, also while it is loaded.</summary>
    private static IMethodSymbol? FindExtension(IMethodSymbol method) =>
        method.MethodKind != MethodKind.Ordinary || PlatformMethods.IsVerified(method) ? null

        // As a static method of the library, it would have the same signature as the one that is static in .NET, which does the same.
        : method is { Name: "Equals", IsStatic: false, ContainingType.SpecialType: SpecialType.System_String, Parameters: [_, { Type.Name: "StringComparison" }] }
            ? Instance.Types.Single(t => t is { Name: "String", ContainingNamespace.Name: "System" }).GetMembers("Equals").OfType<IMethodSymbol>().Single()
        : Instance.Find(method.OriginalDefinition) is IMethodSymbol found && HasSelf(found) != method.IsStatic ? found
        : null;

    /// <summary><c>Parse</c> and <c>TryParse</c> of <c>double</c> and <c>float</c> with only a string, see ADR-0044.</summary>
    private static IMethodSymbol? FindParser(IMethodSymbol method) => method is
    {
        Name: "Parse" or "TryParse",
        Parameters: [{ Type.SpecialType: SpecialType.System_String }, ..],
        ContainingAssembly: not ISourceAssemblySymbol,
    } && SubsetTypes.IsFloating(method.ContainingType) && method.Parameters.Length == (method.Name == "Parse" ? 1 : 2) && (method.Name == "Parse" || method.Parameters[1].RefKind == RefKind.Out)
        ? MethodOf("FloatParser", method.Name, method.ContainingType)
        : null;

    /// <summary>The method that gives the text of a <c>double</c> or <c>float</c>.</summary>
    public static IMethodSymbol FloatText(ITypeSymbol type) => MethodOf("FloatText", "Of", type);

    /// <summary>The method that gives the text of a <c>double</c> with a number of digits after the point.</summary>
    public static IMethodSymbol FixedFloatText => Instance.Types.Single(t => t.Name == "FloatText").GetMembers("Fixed").OfType<IMethodSymbol>().Single();

    private static IMethodSymbol MethodOf(string type, string name, ITypeSymbol number) => Instance.Types.Single(t => t.Name == type)
        .GetMembers(number.SpecialType == SpecialType.System_Single ? $"{name}Single" : name).OfType<IMethodSymbol>().Single();

    public static IPropertySymbol? FindProperty(IPropertySymbol property) =>
        CanHave(property.ContainingType) && !IsExtended(property.ContainingType)
            && Instance.FindMember(property) is { } found
            && found.GetMethod is null == property.GetMethod is null
            && found.SetMethod is null == property.SetMethod is null
                ? found
                : null;

    /// <summary>The members that a loop over a collection uses. They have no counterpart in .NET.</summary>
    /// <param name="End">All positions are below this number.</param>
    /// <param name="HasItemAt">Null if every position has an element.</param>
    /// <param name="ItemsAt">The values that the loop gives to its variables.</param>
    /// <param name="Start">The first position. Null for zero.</param>
    /// <param name="Next">The position after another one. Null for the next number.</param>
    public sealed record LoopMembers(IMethodSymbol End, IMethodSymbol? HasItemAt, ImmutableArray<IMethodSymbol> ItemsAt, IMethodSymbol? Start, IMethodSymbol? Next);

    /// <param name="type">A result of <see cref="FindClass"/>.</param>
    /// <param name="items">See <see cref="LoopMembers.ItemsAt"/>.</param>
    public static LoopMembers FindLoopMembers(INamedTypeSymbol type, params IEnumerable<string> items)
    {
        return new LoopMembers((Find("get_LoopEnd") ?? Find("get_Count"))!, Find("HasItemAt"), [.. items.Select(i => Find(i)!)], Find("get_LoopStart"), Find("NextAfter"));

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

        return RejectElements(method.ContainingType, method);
    }

    /// <param name="type">A result of <see cref="FindClass"/>, or the type of .NET.</param>
    /// <param name="method">A member of the type.</param>
    public static string? RejectElements(INamedTypeSymbol type, IMethodSymbol method)
    {
        if (SubsetTypes.IsOwner(type.TypeArguments.LastOrDefault()) && (type.Name, method.Name) is ("Dictionary" or "SortedDictionary", "ItemAt"))
        {
            return "foreach with a KeyValuePair for each object of a dictionary, because a struct cannot contain an object; use 'var (key, value)' as the variables";
        }

        if (SubsetTypes.IsOwner(type.TypeArguments.LastOrDefault()) && RejectObjects(type.Name, method, type.TypeArguments[^1]) is { } reason)
        {
            string element = type.TypeArguments[^1].ToDisplayString();
            return $"'{method.ToDisplayString()}' for {(type.TypeArguments[^1] is ITypeParameterSymbol ? $"elements of type '{element}', which can stand for a class" : $"objects of class '{element}'")}; {reason}";
        }

        if (method.Name == "ToArray" && type.TypeArguments is [var shared] && SubsetTypes.IsSharedObject(shared) && !SubsetTypes.CanBeNull(shared))
        {
            return $"'{method.ToDisplayString()}', because a new array of objects has null in every element; use the collection itself";
        }

        if ((type.Name, method.Name) is ("PriorityQueue", "TryPeek") && type.TypeArguments.FirstOrDefault(SubsetTypes.IsOwner) is { } copied)
        {
            return $"'{method.ToDisplayString()}' for objects of '{copied.ToDisplayString()}'; it would have to lend an object through 'out'; use 'Count' and 'Peek'";
        }

        if ((type.Name, method.Name) is ("Dictionary" or "SortedDictionary", "ItemAt") && SubsetTypes.IsOwner(type.TypeArguments[0]))
        {
            return "foreach with a KeyValuePair for keys that are objects, because a struct cannot contain an object; use 'var (key, value)' as the variables";
        }

        if (method is { ContainingType.Name: "HashCode", Name: "Combine" or "Add" } && method.TypeArguments.FirstOrDefault(a => !Comparisons.HasKnownCode(a)) is { } hashed)
        {
            return $"'HashCode.{method.Name}' for a value of type '{hashed.ToDisplayString()}'; it must be an integer, bool, char, enum, string, a tuple or record struct of these, or a struct with 'IEquatable<T>' and 'GetHashCode()'";
        }

        if (type.TypeArguments.LastOrDefault(a => SmallTypes.KindOf(a) == TupleKind.Text) is { } tuple && (type.Name == "PriorityQueue" || SymbolEqualityComparer.Default.Equals(tuple, type.TypeArguments[^1]))
            && (method.Parameters.Any(p => p.RefKind == RefKind.Out) || (type.Name, method.Name, method.Parameters.Length) is ("Nullable", "GetValueOrDefault", 0)))
        {
            return $"'{method.ToDisplayString()}', because it can give '{tuple.ToDisplayString()}' without a value, and the {SmallTypes.WithoutValue(tuple).What} in it is null then; declare the {SmallTypes.WithoutValue(tuple).What} as '{SmallTypes.WithoutValue(tuple).Type}?' in the tuple";
        }

        (bool isSupported, string needed) = (type.Name, method.Name) switch
        {
            ("List", "Contains" or "IndexOf" or "LastIndexOf" or "Remove") or ("Stack" or "Queue", "Contains") =>
                (Comparisons.CanBeCompared(type.TypeArguments[0]), "numbers, bools, chars, enums, strings, structs of these, or of a type with 'IEquatable<T>'"),
            ("List", "Sort") when !method.Parameters.IsEmpty => (true, ""),
            ("List", "Sort" or "BinarySearch") => (Comparisons.CanBeSorted(type.TypeArguments[0]), "numbers, bools, chars, enums, strings, tuples of these or of a type with 'IComparable<T>'" + (method.Name == "Sort" ? "; or give 'Sort' a comparison, as in 'Sort((a, b) => a.Age - b.Age)'" : "")),
            _ => (true, ""),
        };
        return isSupported ? null : $"'{method.ToDisplayString()}', because the elements are not {needed}";
    }

    /// <summary>
    /// Why a member only supports elements that are values, or null. It would copy an object or compare it. C# has no way to
    /// say this in the declaration of the member, so the library relies on this table, see ADR-0021.
    /// </summary>
    private static string? RejectObjects(string type, IMethodSymbol method, ITypeSymbol element) => (type, method.Name) switch
    {
        ("List", "Contains" or "IndexOf" or "LastIndexOf" or "Remove") or ("Stack" or "Queue", "Contains") when !Comparisons.HasOwn(element, Comparisons.Equality) =>
            "it compares objects by identity, and no object that can be passed is in the collection; compare their values in a loop, or implement 'IEquatable<T>'",
        ("List", "Sort") when method.Parameters.IsEmpty && !Comparisons.HasOwn(element, Comparisons.Order) => "they have no order; implement 'IComparable<T>', or give 'Sort' a comparison, as in 'Sort((a, b) => a.Age - b.Age)'",
        ("List", "BinarySearch") when !Comparisons.HasOwn(element, Comparisons.Order) => "they have no order; implement 'IComparable<T>'",
        ("List", "ForEach") => "each call would take its object out of the list; write a 'foreach' loop",
        ("List" or "Stack" or "Queue", "ToArray") => "it would copy every object",
        ("Stack" or "Queue", "TryPeek") => "it would have to lend an object through 'out'; use 'Count' and 'Peek'",
        ("Dictionary" or "SortedDictionary", "TryGetValue") => "it would have to lend an object through 'out'; use 'ContainsKey' and the indexer",
        _ => null,
    };

    /// <summary>What a program can call to take an object out of a collection that lends it, or null.</summary>
    public static string? FindTaker(ITypeSymbol? type) => FindClass(type)?.Name switch
    {
        "Stack" => "Pop",
        "Queue" => "Dequeue",
        "Dictionary" => "Remove(key, out var value)",
        "PriorityQueue" => "Dequeue",
        _ => null,
    };

    /// <summary>
    /// The constructor with a capacity and the method that adds an element, for a type that a collection expression can create, or none.
    /// </summary>
    public static ImmutableArray<IMethodSymbol> CreatorsOf(INamedTypeSymbol type) => FindClass(type)?.Name != "List" ? [] :
    [
        type.InstanceConstructors.Single(c => c.Parameters is [{ Type.SpecialType: SpecialType.System_Int32 }]),
        type.GetMembers("Add").OfType<IMethodSymbol>().Single(),
    ];

    /// <summary>
    /// Whether a method gives an element through each of its <c>out</c> parameters exactly when it returns true. The variable of the
    /// caller then has an object, if null is not an element. .NET says so with <c>[MaybeNullWhen(false)]</c>.
    /// </summary>
    public static bool GivesElementIfTrue(IMethodSymbol method) => (FindClass(method.ContainingType)?.Name, method.Name, method.Parameters.Length) is
        ("Stack", "TryPop" or "TryPeek", 1) or ("Queue", "TryDequeue" or "TryPeek", 1) or ("Dictionary" or "SortedDictionary", "Remove" or "TryGetValue", 2)
            or ("PriorityQueue", "TryDequeue" or "TryPeek", 2) or ("Channel", "Receive", 1);

    /// <summary>
    /// What a call of <c>Unwrap</c> or <c>UnwrapErr</c> calls instead if it gives something away that moves: a method that takes the whole
    /// result or option by value, see ADR-0030, section 9. Null for every other method.
    /// </summary>
    /// <param name="method">With type arguments. Of SafeSharp.Core or of the library.</param>
    public static IMethodSymbol? FindTaking(IMethodSymbol method) => ContentOf(method) is { } content && SubsetTypes.IsMoved(content)
        ? ProgramSymbols.Construct(
            Instance.Types.Single(t => t.Name == "Contents").GetMembers($"{method.Name}Of{method.ContainingType.Name}").OfType<IMethodSymbol>().Single(),
            method.ContainingType.TypeArguments)
        : null;

    /// <summary>The type of what <c>Unwrap</c> or <c>UnwrapErr</c> of a result or an option returns, or null for every other method.</summary>
    public static ITypeSymbol? ContentOf(IMethodSymbol method) => method is { Name: "Unwrap" or "UnwrapErr", ContainingType: { IsUnion: true } type }
        && (IsDeclaredIn(type) || FindStruct(type) is not null)
            ? type.TypeArguments[method.Name == "Unwrap" ? 0 : 1]
            : null;

    /// <summary>What to add to a message about a result or option that <see cref="FindTaking"/> moves, because only a type tells that it does.</summary>
    public static string ReasonToTake(IMethodSymbol method)
    {
        var type = method.ContainingType;
        var looking = SubsetTypes.CasesOf(type)[method.Name == "Unwrap" ? 0 : 1];
        return $"; '{method.Name}()' takes the whole {(type.Name == "Option" ? "option" : "result")}, 'is {looking.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)} x' only looks at it";
    }

    /// <summary>How a method of the library itself ends the program, or null.</summary>
    public static MirFailure? FindFailure(IMethodSymbol method) =>
        Contains(method) && Instance._failures.TryGetValue(method, out var failure) ? failure : null;

    /// <summary>What the compiler does instead of calling a method of the library itself, or null.</summary>
    public static PlatformMethod? FindIntrinsic(IMethodSymbol method) =>
        Contains(method) && (method.ContainingType.Name is "Values" or "Input" or "Files" or "Network" or "Surroundings" || method is { Name: "Seed", ContainingType.Name: "TextHash" })
            ? Enum.Parse<PlatformMethod>(method.Name)
            : null;

    /// <summary>
    /// Whether a method of the library starts threads or uses a lock, see ADR-0038. Its code only names the methods that the
    /// backend then calls in the right way. The other two do it with the content of the lock, although they do not change their object for their
    /// callers.
    /// </summary>
    public static bool IsForThreads(IMethodSymbol method) => method.IsGenericMethod && (method.ContainingType.Name, method.Name) is ("Threads", "Run") or ("Locked", _) or ("StartedJobs", "Begin") && IsDeclaredIn(method);

    /// <summary>Whether the class is <c>Locked&lt;T&gt;</c> of the library.</summary>
    public static bool IsLock(ITypeSymbol type) => type.Name == "Locked" && IsDeclaredIn(type);

    /// <summary>Whether the resource is a thread, which <c>using</c> waits for, see ADR-0056.</summary>
    public static bool IsThread(ITypeSymbol type) => type.Name == "Worker" && IsDeclaredIn(type);

    /// <summary>Whether the class is <c>Shared&lt;T&gt;</c> of the library, see ADR-0054.</summary>
    public static bool IsShared(ITypeSymbol type) => type.Name == "Shared" && IsDeclaredIn(type);

    /// <summary>
    /// Whether an interface is one of those that the methods for threads need. Programs and the library both use those of
    /// SafeSharp.Core.
    /// </summary>
    public static bool IsInterfaceForThreads(ITypeSymbol type) =>
        type is { TypeKind: TypeKind.Interface, Name: "IWork" or "IChange" or "IAttempt" or "IJob", ContainingAssembly: { Name: "SafeSharp.Core" } and not ISourceAssemblySymbol };

    /// <summary>
    /// Whether the method does not change its object. The attribute <c>[Pure]</c> only exists in the source of SafeSharp.Core.
    /// </summary>
    public static bool IsPureForThreads(IMethodSymbol method) => (method.ContainingType.Name == "IWork" || method.Name == "CanChange") && IsInterfaceForThreads(method.ContainingType);

    /// <summary>The methods of these interfaces. No code of a program declares them, but it can implement and call them.</summary>
    public static IEnumerable<IMethodSymbol> MethodsForThreads(Compilation compilation) => new[] { "IWork`1", "IChange`1", "IAttempt`1", "IJob" }
        .Select(n => compilation.GetTypeByMetadataName($"SafeSharp.{n}"))
        .Where(t => t is not null && IsInterfaceForThreads(t))
        .SelectMany(t => t!.GetMembers().OfType<IMethodSymbol>());

    /// <summary>What the library has for a member of a span, see ADR-0050.</summary>
    public static IMethodSymbol FindSpanMember(string name, ITypeSymbol element) =>
        ProgramSymbols.Construct(Instance.Types.Single(t => t.Name == "SpanMembers").GetMembers(name).OfType<IMethodSymbol>().Single(), [element]);

    /// <summary>The method that compares two numbers, chars, bools or strings. A string can be null.</summary>
    public static IMethodSymbol FindOrder(ITypeSymbol type) => SubsetTypes.IsString(type)
        ? MembersFor(type, "Compare").Single(m => m.Parameters.Length == 2)
        : MembersFor(type, "CompareTo").Single();

    /// <summary>The <c>GetHashCode()</c> of a number, char or bool.</summary>
    public static IMethodSymbol FindCode(ITypeSymbol type) => MembersFor(type, nameof(GetHashCode)).Single();

    /// <summary>A method that puts the results of <c>GetHashCode()</c> together.</summary>
    public static IMethodSymbol CodeMixer(string name) => Instance.Types.Single(t => t.Name == "CodeMixer").GetMembers(name).OfType<IMethodSymbol>().Single();

    private static IEnumerable<IMethodSymbol> MembersFor(ITypeSymbol type, string name) =>
        Instance.Types.Single(t => t.Name == type.Name && t.IsStatic && t.ContainingNamespace.Name == "System").GetMembers(name).OfType<IMethodSymbol>();

    /// <summary>What exchanges two objects of an array.</summary>
    public static IMethodSymbol SwapInArray(ITypeSymbol element) =>
        ProgramSymbols.Construct(Instance.Types.Single(t => t.Name == "Slot").GetMembers("Swap").OfType<IMethodSymbol>().Single(), [element]);

    /// <summary>What exchanges two objects of a list.</summary>
    /// <param name="list">A result of <see cref="FindClass"/>.</param>
    public static IMethodSymbol SwapInList(INamedTypeSymbol list) => list.GetMembers("Swap").OfType<IMethodSymbol>().Single();

    /// <summary>The method that <c>Environment.GetEnvironmentVariable</c> is.</summary>
    public static IMethodSymbol FindVariable => Instance.Types.Single(t => t.Name == "Variables").GetMembers("Find").OfType<IMethodSymbol>().Single();

    /// <summary>The method that <c>Console.In.ReadToEnd()</c> is.</summary>
    public static IMethodSymbol ReadToEnd => Instance.Types.Single(t => t.Name == "Streams").GetMembers("ReadToEnd").OfType<IMethodSymbol>().Single();

    /// <summary>The method that gives the arguments of the program.</summary>
    public static IMethodSymbol ProgramArguments => Instance.Types.Single(t => t.Name == "Streams").GetMembers("Arguments").OfType<IMethodSymbol>().Single();

    /// <summary>The method that hashes a <c>string?</c>.</summary>
    public static IMethodSymbol TextHash => Instance.Types.Single(t => t.Name == "TextHash").GetMembers("Of").OfType<IMethodSymbol>().Single();

    /// <summary>Whether the symbol is declared in the library. Nobody can have such a symbol before the library is loaded.</summary>
    public static bool Contains(ISymbol symbol) =>
        Loaded.IsValueCreated && SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, Instance._assembly);

    public static bool IsAnyValue(ITypeSymbol type) => Loaded.IsValueCreated && SymbolEqualityComparer.Default.Equals(type, Instance.AnyValue);

    /// <summary>
    /// Whether the symbol is declared in the source of the library, also while it is loaded. Some rules are different there:
    /// it knows which of its members are only used with values, and which places have an object, see ADR-0021.
    /// </summary>
    public static bool IsDeclaredIn(ISymbol symbol) => symbol.ContainingAssembly is ISourceAssemblySymbol { Name: AssemblyName };

    /// <summary>
    /// Whether the method appends the parts of an interpolated string one by one, see ADR-0027. The library has no such method;
    /// the compiler calls another one for each part.
    /// </summary>
    public static bool IsAppendOfParts(IMethodSymbol method) => method is
    {
        Name: "Append" or "AppendLine",
        ContainingType: { Name: "StringBuilder" } type,
        Parameters: [{ Type: { Name: "AppendInterpolatedStringHandler", ContainingType: { } container } }],
    } && SymbolEqualityComparer.Default.Equals(container, type) && CanHave(type);

    /// <param name="type">The type of the only parameter, or none for a method without parameters.</param>
    public static IMethodSymbol FindAppend(SpecialType type, string name = "Append") =>
        Instance.Types.Single(t => t.Name == "StringBuilder").GetMembers(name).OfType<IMethodSymbol>()
            .Single(m => type == SpecialType.None ? m.Parameters.IsEmpty : m.Parameters is [{ Type.SpecialType: var parameter }] && parameter == type);

    /// <summary>
    /// Whether the method is the <c>ToString()</c> of a class of the library. Its class is sealed and declares it, so a call is
    /// never virtual.
    /// </summary>
    public static bool IsTextOf(IMethodSymbol method) => method is { Name: "ToString", IsOverride: true, IsSealed: false, Parameters.IsEmpty: true } && IsDeclaredIn(method);

    /// <summary>
    /// The values of .NET that have members in the library, see ADR-0043. The library cannot declare these types again, so it has a static
    /// class for each. A class or struct of the library never stands for the type itself.
    /// </summary>
    private static bool IsExtended(ITypeSymbol type) => type.SpecialType is SpecialType.System_String or SpecialType.System_Char or SpecialType.System_Boolean
        || SubsetTypes.IsInteger(type) || SubsetTypes.IsFloating(type);

    /// <summary>Whether the method of the library stands for one that .NET calls on a value. The value is then its first argument.</summary>
    private static bool HasSelf(ISymbol member) => member is IMethodSymbol { IsStatic: true, Parameters: [{ Name: "self" }, ..] };

    /// <summary>The method of the library that gets a string, number, char or bool as its first argument, on which .NET calls it, or null.</summary>
    public static IMethodSymbol? FindMemberOfValue(IMethodSymbol method) => !method.IsStatic && IsExtended(method.ContainingType) ? FindMethod(method) : null;

    /// <summary>The only method of the library with this name in a class that programs cannot name.</summary>
    public static IMethodSymbol FindInternal(string type, string name) =>
        Instance.Types.Single(t => t.Name == type).GetMembers(name).OfType<IMethodSymbol>().Single();

    /// <summary>The method of the library that writes an integer of this type with a format.</summary>
    public static IMethodSymbol FindFormatter(ITypeSymbol type) => Instance.Types.Single(t => t.Name == type.Name && t.IsStatic && t.ContainingNamespace.Name == "System")
        .GetMembers("ToString").OfType<IMethodSymbol>().Single();

    /// <summary>The identifier of the member of .NET that a definition of the library stands for.</summary>
    public static string SignatureOfMember(ISymbol definition)
    {
        string signature = SignatureOf(definition);
        if (!HasSelf(definition))
        {
            return signature;
        }

        string self = SignatureOf(((IMethodSymbol)definition).Parameters[0].Type)[2..];
        return ((IMethodSymbol)definition).Parameters.Length == 1 ? signature.Replace($"({self})", "", StringComparison.Ordinal) : signature.Replace($"({self},", "(", StringComparison.Ordinal);
    }

    private static string SignatureOf(ISymbol definition) =>
        DocumentationCommentId.CreateDeclarationId(definition) ?? throw new InvalidOperationException($"'{definition}' has no identifier.");

    /// <summary>Whether it is worth loading the library to look for the type.</summary>
    private static bool CanHave(INamedTypeSymbol? type) =>
        type is not null && Names.Contains(type.Name) && type.ContainingAssembly is not (null or ISourceAssemblySymbol);

    private static INamedTypeSymbol? FindType(INamedTypeSymbol type)
    {
        if (!CanHave(type) || IsExtended(type) || Instance.Find(type.OriginalDefinition) is not INamedTypeSymbol definition)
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
        .WithOptions(CSharpProgram.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary))
        .WithAssemblyName(AssemblyName);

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
