using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>The part of the .NET library that SafeSharp implements itself, see ADR-0023.</summary>
public class StandardLibraryTests
{
    private static readonly SymbolDisplayFormat Signature = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeRef | SymbolDisplayMemberOptions.IncludeAccessibility
            | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeContainingType | SymbolDisplayMemberOptions.IncludeConstantValue,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeModifiers
            | SymbolDisplayParameterOptions.IncludeDefaultValue,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor);

    public static TheoryData<string> PublicSymbols =>
        [.. StandardLibrary.Instance.PublicSymbols.Select(StandardLibrary.SignatureOfMember).Order(StringComparer.Ordinal)];

    /// <summary>The static classes with the members of strings, numbers, characters and bools, see ADR-0043.</summary>
    private static bool IsOfValue(ISymbol member) => (member as INamedTypeSymbol ?? member.ContainingType) is { IsStatic: true, ContainingNamespace.Name: "System", Name: not ("Console" or "Math") };

    /// <summary>docs/library.md is written by hand, so this finds only what it forgets.</summary>
    [Fact]
    public void The_page_about_the_library_names_every_public_member()
    {
        string page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "library.md"));
        var names = StandardLibrary.Instance.PublicSymbols
            .Where(s => !(s is INamedTypeSymbol && IsOfValue(s)) && s is INamedTypeSymbol or IPropertySymbol { IsIndexer: false } or IMethodSymbol { MethodKind: MethodKind.Ordinary, Name: not "Dispose" })
            .Select(s => s.Name).Distinct().ToArray();

        Assert.Contains("TrimExcess", names);
        Assert.Equal([], [.. names.Where(n => !System.Text.RegularExpressions.Regex.IsMatch(page, $@"`[^`]*\b{n}\b[^`]*`"))]);
    }

    /// <summary>Also the names of parameters, because a program can use them.</summary>
    [Theory]
    [MemberData(nameof(PublicSymbols))]
    public void Every_public_member_has_the_signature_of_dotnet(string id)
    {
        var ours = StandardLibrary.Instance.PublicSymbols.Single(s => StandardLibrary.SignatureOfMember(s) == id);

        // The only indexer with a name of its own, which the subset cannot give it. No program can use the name.
        string name = id.Replace("StringBuilder.get_Item(", "StringBuilder.get_Chars(", StringComparison.Ordinal)
            .Replace("StringBuilder.set_Item(", "StringBuilder.set_Chars(", StringComparison.Ordinal);
        var theirs = Assert.Single(DocumentationCommentId.GetSymbolsForDeclarationId(name, CSharpProgram.Create()));

        if (IsOfValue(ours))
        {
            CompareOfValue(theirs, ours);
            return;
        }

        Assert.Equal(theirs.ToDisplayString(Signature), ours.ToDisplayString(Signature));
        Assert.Equal((theirs.Kind, theirs.IsStatic, theirs.DeclaredAccessibility), (ours.Kind, ours.IsStatic, ours.DeclaredAccessibility));
    }

    /// <summary>A method of an object is static in the library, and its first parameter is the object. The class stands for a type of another kind.</summary>
    private static void CompareOfValue(ISymbol theirs, ISymbol ours)
    {
        Assert.Equal(theirs.DeclaredAccessibility, ours.DeclaredAccessibility);
        if (theirs is not IMethodSymbol expected)
        {
            Assert.IsType<INamedTypeSymbol>(ours, exactMatch: false);
            return;
        }

        var method = Assert.IsType<IMethodSymbol>(ours, exactMatch: false);
        var parameters = method.Parameters;
        if (!expected.IsStatic)
        {
            Assert.Equal(("self", expected.ContainingType.SpecialType, NullableAnnotation.NotAnnotated), (parameters[0].Name, parameters[0].Type.SpecialType, parameters[0].Type.IsReferenceType ? parameters[0].NullableAnnotation : NullableAnnotation.NotAnnotated));
            parameters = parameters.RemoveAt(0);
        }

        Assert.True(method.IsStatic);
        Assert.Equal(expected.ReturnType.ToDisplayString(Signature), method.ReturnType.ToDisplayString(Signature));
        Assert.Equal(expected.Parameters.Select(p => $"{p.ToDisplayString(Signature)} {p.NullableAnnotation}"), parameters.Select(p => $"{p.ToDisplayString(Signature)} {p.NullableAnnotation}"));
    }

    /// <summary>
    /// CS0436: .NET has a type with the same name, and C# chooses the one of the library, as intended. CS1718: a comparison
    /// of a number with itself, which finds NaN.
    /// </summary>
    [Fact]
    public void The_official_compiler_accepts_the_library_with_only_two_kinds_of_warnings() =>
        Assert.Equal(["CS0436", "CS1718"], StandardLibrary.CreateCompilation().GetDiagnostics(TestContext.Current.CancellationToken).Select(d => d.Id).Distinct().Order());

    /// <summary>
    /// SipHash-1-3 of the bytes of UTF-16 with the keys 0 and 2^64 - 1, because the seed is 0 on .NET. The numbers come from another
    /// implementation, which gives the same hashes of bytes as the one in CPython.
    /// </summary>
    [Fact]
    public void The_hash_of_a_string_is_SipHash()
    {
        using var image = new MemoryStream();
        Assert.True(StandardLibrary.CreateCompilation().Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success);
        var hash = System.Reflection.Assembly.Load(image.ToArray()).GetType("SafeSharp.Library.TextHash", throwOnError: true)!.GetMethod("Of")!.CreateDelegate<Func<string?, ulong>>();

        Assert.Equal(
            [0ul, 0x6B3C_89E2_38A4_996E, 0x47A0_2831_429D_43F8, 0x5A6B_E859_A515_1260, 0x7883_98F4_CE9B_FA6C, 0x6465_1C10_E2DD_6FD6, 0x8789_FCD0_AB6B_897E],
            new[] { null, "", "a", "abc", "abcd", "caf\u00e9 \U0001F600", new string('x', 200) }.Select(hash));
    }

    /// <summary>
    /// A program only contains the methods that it uses, so the analyses see all of them only here. The members of a
    /// generic type are the same for all values, and for all objects of the same kind, see ADR-0021.
    /// </summary>
    [Theory]
    [InlineData("int")]
    [InlineData("C")]
    [InlineData("C?")]
    [InlineData("string")]
    [InlineData("string?")]
    [InlineData("S")]
    [InlineData("int[]")]
    public void Every_method_of_the_library_is_valid_for(string element)
    {
        string[] methods = Lower(element, isOnlyForResults: false);
        Assert.Contains("RemoveRange", methods);
        Assert.True(methods.Length > (element == "int" ? 110 : 70), $"{methods.Length}");
    }

    /// <summary>What a result or an option can have, but not a collection, see ADR-0030, section 9.</summary>
    [Theory]
    [InlineData("M")]
    [InlineData("U")]
    [InlineData("V")]
    [InlineData("SafeSharp.Option<C>")]
    [InlineData("SafeSharp.Result<string, int>")]
    public void Every_method_of_a_result_is_valid_for(string element)
    {
        string[] methods = Lower(element, isOnlyForResults: true);
        Assert.Contains(element is "V" or "SafeSharp.Result<string, int>" ? "Unwrap" : "UnwrapOfResult", methods);
        Assert.Equal(element is "V" or "SafeSharp.Result<string, int>", methods.Contains("get_Value"));
    }

    /// <summary>Verifies the methods and returns their names.</summary>
    private static string[] Lower(string element, bool isOnlyForResults)
    {
        var tree = CSharpProgram.Parse(SourceText.From($"static class Program {{ static void Main() {{ }} static {element} Element() => throw null!; }} sealed class C {{ }} struct S {{ public string? Text; public int Number; }} struct M {{ public C? Object; }} union U(C, S); union V(S, int);"), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        var program = compilation.GetTypeByMetadataName("Program")!;
        var argument = program.GetMembers("Element").OfType<IMethodSymbol>().Single().ReturnType;
        var key = Comparisons.CanBeKey(argument) ? argument : compilation.GetSpecialType(SpecialType.System_Int32);
        var ordered = Comparisons.CanBeSorted(argument) && !SubsetTypes.CanBeNull(argument) ? argument : compilation.GetSpecialType(SpecialType.System_Int32);
        var sink = new DiagnosticSink("p.cs");
        var symbols = new ProgramSymbols(compilation, [], [new MethodBody(program.GetMembers("Main").OfType<IMethodSymbol>().Single(), Body: null, [])]);
        IMethodSymbol[] methods =
        [
            .. StandardLibrary.Instance.Bodies.Select(b => b.Symbol)
                .Where(m => !PlatformMethods.IsVerified(m) && !StandardLibrary.IsForThreads(m)) // The runtime implements them; ThreadTests has programs.
                .Where(m => m.MethodKind != MethodKind.Constructor || !StandardLibrary.IsThread(m.ContainingType)) // No program has it: only the runtime creates a worker.
                .Where(m => !m.TypeParameters.Concat(m.ContainingType.TypeParameters).Any(p => p.ConstraintTypes.Any(c => c.Name == "IJob"))) // The elements are no jobs; the fixtures started_* have some.
                .Where(m => !isOnlyForResults || SubsetTypes.IsCase(m.ContainingType) || m.ContainingType is { IsUnion: true } or { Name: "Contents" })
                .Select(m => WithElement(m, argument, key, ordered))
                .Where(m => !SubsetTypes.IsMovedStruct(argument) || m is not { AssociatedSymbol: IPropertySymbol property } || !SubsetTypes.IsContentOfCase(property)) // A use of it is the place itself.
                .Select(m => StandardLibrary.FindTaking(m) ?? m)
                .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)
                .Where(m => m.ContainingType.Name != "Arrays" || (SubsetTypes.IsCopy(argument) && (!m.Name.StartsWith("Sort", StringComparison.Ordinal) || Comparisons.CanBeSorted(argument)))) // See LendingMember.
                .Where(m => StandardLibrary.RejectElements(m.ContainingType, m) is null && (m.ContainingType is not { IsValueType: true, IsGenericType: true } type || SubsetTypes.IsStruct(type)
                        || SubsetTypes.IsLibraryStructWithText(type) || SubsetTypes.IsUnion(type) || SubsetTypes.IsCase(type))),
        ];
        foreach (var method in methods)
        {
            symbols.GetMethod(method, lendsExclusively: false, symbols.UnknownDelegatesOf(method));
        }

        var result = RoslynFrontend.Lower(compilation.GetEntryPoint(TestContext.Current.CancellationToken)!, symbols, sink);

        Assert.Empty(sink.ToSorted());
        Assert.True(result!.Program.Methods.Length > methods.Length, "Main is missing.");
        return [.. methods.Select(m => m.AssociatedSymbol is null ? m.Name : m.MetadataName)];
    }

    /// <summary>The method of the type with these type arguments.</summary>
    /// <param name="key">For a type parameter that never stands for objects.</param>
    private static IMethodSymbol WithElement(IMethodSymbol method, ITypeSymbol argument, ITypeSymbol key, ITypeSymbol ordered)
    {
        var type = method.ContainingType;
        var member = type.IsGenericType ? ProgramSymbols.MemberOf(ProgramSymbols.Construct(type, type.TypeParameters.Select(Argument)), method) : method;
        return member.IsGenericMethod ? ProgramSymbols.Construct(member, member.TypeParameters.Select(Argument)) : member;

        ITypeSymbol Argument(ITypeParameterSymbol parameter) => SubsetTypes.IsValueParameter(parameter) || parameter is { Name: "TKey", ContainingType.Name: not "SortedDictionary" } or { ContainingType.Name: "Table" or "HashSet" } ? key
            : parameter is { Name: "TPriority" } or { Name: "TKey" } or { ContainingType.Name: "Tree" or "SortedSet" or "Introsort" } ? ordered : argument;
    }

    /// <summary>Its public types are those that the library implements, with all of their members, see ADR-0028.</summary>
    [Fact]
    public void The_library_implements_all_of_SafeSharp_Core()
    {
        var core = (IAssemblySymbol)CSharpProgram.Create().GetAssemblyOrModuleSymbol(ReferenceAssemblies.Core)!;
        var types = ((INamespaceSymbol)core.GlobalNamespace.GetMembers("SafeSharp").Single()).GetTypeMembers()
            .Where(t => t.DeclaredAccessibility == Accessibility.Public && t.TypeKind != TypeKind.Interface) // Both sides use the interfaces for threads of SafeSharp.Core.
            .ToArray();
        Assert.Equal(["AtomicLong", "Channel", "Connection", "Err", "FileReader", "FileWriter", "IoError", "Listener", "Locked", "None", "Ok", "Option", "Result", "Shared", "Some", "Threads", "Worker"], types.Select(t => t.Name).Order(StringComparer.Ordinal));

        // The library uses the enum itself. No program can call Dispose, see ADR-0036.
        var expected = types.Where(t => t.TypeKind != TypeKind.Enum).SelectMany(t => t.GetMembers().Prepend(t))
            .Where(s => s.DeclaredAccessibility == Accessibility.Public && s is not ({ Name: "Value" or "get_Value", ContainingType.IsUnion: true } or { Name: "Dispose" }));
        var ours = StandardLibrary.Instance.PublicSymbols.Where(s => (s as INamedTypeSymbol ?? s.ContainingType).ContainingNamespace.Name == "SafeSharp");
        Assert.Equal(expected.Select(DocumentationCommentId.CreateDeclarationId).Order(), ours.Select(DocumentationCommentId.CreateDeclarationId).Order());
    }

    /// <summary>The program's own types come first, as C# says in a warning, and nothing of the library stands for them.</summary>
    [Fact]
    public void A_program_can_have_its_own_result()
    {
        var program = RoslynFrontend.Compile("p.cs", """
            namespace SafeSharp { struct Ok<T> where T : unmanaged { public int X; } }
            static class Program { static int Main() { var x = new SafeSharp.Ok<int> { X = 3 }; return x.X; } }
            """).Program!.Program;

        Assert.Equal(["Program.Main()"], program.Methods.Select(m => m.Name));
        Assert.Equal("X", Assert.Single(Assert.Single(program.Classes).Fields).Name);
    }

    [Fact]
    public void A_program_contains_only_what_it_uses()
    {
        var program = Compile("var l = new List<byte>(); l.Add(1); return l.Count;").Program!.Program;

        Assert.Equal(
            ["Program.Main()", "System.Collections.Generic.List<byte>..ctor()", "System.Collections.Generic.List<byte>.Add(u8)",
             "System.Collections.Generic.List<byte>.get_Count()", "System.Collections.Generic.List<byte>.Grow(i32)",
             "SafeSharp.Library.Growth.Next(i32,i32)", "System.Collections.Generic.List<byte>.set_Capacity(i32)",
             "SafeSharp.Library.Slot.Take<byte>(ref u8)"],
            program.Methods.Select(m => m.Name));
        Assert.Equal(["System.Collections.Generic.List<byte>"], program.Classes.Select(c => c.Name));
    }

    [Fact]
    public void A_program_without_collections_contains_nothing_of_the_library() =>
        Assert.Equal(["Program.Main()"], Compile("return 1;").Program!.Program.Methods.Select(m => m.Name));

    [Theory]
    [InlineData("l.CopyTo(new int[1]); return 0;", "SS206 'System.Collections.Generic.List<int>.CopyTo(int[])' is not one of the members of the .NET library that SafeSharp supports")]
    [InlineData("l.AddRange(new int[1]); return 0;", "SS206 'System.Collections.Generic.List<int>.AddRange(System.Collections.Generic.IEnumerable<int>)' is")]
    [InlineData("l.Reverse(0, 1); return 0;", "SS206 'System.Collections.Generic.List<int>.Reverse(int, int)' is")]
    [InlineData("var m = new List<int>(l); return 0;", "SS206 'System.Collections.Generic.List<int>.List(System.Collections.Generic.IEnumerable<int>)' is")]
    [InlineData("List<int> m = new(new int[1]); return 0;", "SS206 'System.Collections.Generic.List<int>.List(System.Collections.Generic.IEnumerable<int>)' is")]
    [InlineData("var s = new Stack<int>(); return s.Capacity;", "SS206 'System.Collections.Generic.Stack<int>.Capacity' is")]
    [InlineData("var e = l.GetEnumerator(); return 0;", "SS206 'System.Collections.Generic.List<int>.GetEnumerator()' is")]
    [InlineData("return l.GetHashCode();", "SS206 'object.GetHashCode()' is")]
    [InlineData("return (int)Math.Sin(1);", "SS206 'System.Math.Sin(double)' is")]
    [InlineData("return (int)Math.Round(1.5, 0);", "SS206 'System.Math.Round(double, int)' is")]
    [InlineData("return (int)Math.Max(1m, 2m);", "SS206 'System.Math.Max(decimal, decimal)' is")]
    [InlineData("return new LinkedList<int>().Count;", "SS100 not supported: property 'System.Collections.Generic.LinkedList<int>.Count'")]
    [InlineData("return new Dictionary<int, int>().Capacity;", "SS206 'System.Collections.Generic.Dictionary<int, int>.Capacity' is")]
    [InlineData("var d = new Dictionary<int, int>(new Dictionary<int, int>()); return 0;", "SS206 'System.Collections.Generic.Dictionary<int, int>.Dictionary(")]
    [InlineData("new KeyValuePair<int, int>(1, 2).Deconstruct(out int a, out int b); return 0;", "SS206 'System.Collections.Generic.KeyValuePair<int, int>.Deconstruct(out int, out int)' is")]
    [InlineData("var p = new KeyValuePair<int, int[]>(1, new int[1]); return 0;", "SS100 not supported: type 'KeyValuePair<int, int[]>'; the type arguments of a struct must be")]
    [InlineData("var s = new HashSet<float>(); return 0;", "SS100 not supported: type 'HashSet<float>'; the keys must be integers, bools, chars, enums, strings or structs of these")]
    [InlineData("var s = new HashSet<KeyValuePair<int, double>>(); return 0;", "SS100 not supported: type 'HashSet<KeyValuePair<int, double>>'; the keys must be")]
    [InlineData("var s = new HashSet<string?>(); return 0;", "SS100 not supported: type 'HashSet<string?>'; the keys must be")]
    [InlineData("var d = new Dictionary<List<int>, int>(); return 0;", "SS100 not supported: type 'Dictionary<List<int>, int>'; the keys must be")]
    [InlineData("new List<KeyValuePair<int, int>>().Sort(); return 0;", "SS100 not supported: 'System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, int>>.Sort()', because the elements are not")]
    [InlineData("foreach (long k in new Dictionary<int, int>().Keys) { } return 0;", "SS100 not supported: a foreach variable of type 'long' for elements of type 'int'")]
    [InlineData("foreach (var (a, b) in l) { } return 0;", "CS")]
    [InlineData("var d = new Dictionary<int, int>(); foreach (var (a, b, c) in d) { } return 0;", "CS")]
    [InlineData("var d = new Dictionary<int, int>(); foreach (var (a, b) in d) { l = new(); d = new(); } return 0;", "SS208 'd' ")]
    [InlineData("return (int)SafeSharp.Library.Values.Hash(1);", "CS0400|CS0103|CS0234|CS0246")]
    [InlineData("List<KeyValuePair<string, int>> m = new(); return 0;", "SS100 not supported: type 'List<KeyValuePair<string, int>>'; the elements of a collection must be numbers, bools, chars, enums, strings, KeyValuePairs without strings, structs or classes of the program, or collections or arrays of these")]
    [InlineData("var m = new List<List<decimal>>(); return 0;", "SS100 not supported: type 'decimal'")]
    [InlineData("var m = new Queue<object[]>(); return 0;", "SS100 not supported: type 'object'")]
    [InlineData("var m = new Queue<int[,]>(); return 0;", "SS100 not supported: type 'Queue<int[,]>'; the elements")]
    [InlineData("var m = new HashSet<int[]>(); return 0;", "SS100 not supported: type 'HashSet<int[]>'; the keys")]
    [InlineData("var m = new Stack<int?>(); return 0;", "SS100 not supported: type 'int?'; only a class, a string, an array or a type parameter without a constraint can be nullable")]
    [InlineData("foreach (long i in l) { } return 0;", "SS100 not supported: a foreach variable of type 'long' for elements of type 'int'; C# would convert each element")]
    [InlineData("foreach (byte i in l) { } return 0;", "SS100 not supported: a foreach variable of type 'byte' for elements of type 'int'")]
    [InlineData("var d = new Dictionary<int, KeyValuePair<int, int>>(); foreach (var (k, (a, b)) in d) { } return 0;", "SS100 not supported: this form of foreach; it needs one variable, or 'var (key, value)' for a dictionary")]
    [InlineData("var d = new Dictionary<int, KeyValuePair<int, int>>(); foreach (var (_, (a, _)) in d) { } return 0;", "SS100 not supported: this form of foreach")]
    [InlineData("var (a, b) = new KeyValuePair<int, int>(1, 2); return a;", "SS100 not supported: deconstruction into several variables")]
    [InlineData("ref readonly var r = ref l; r.Add(1); return 0;", "SS209 'r' cannot be changed here, because 'r' is a shared reference; use 'ref' instead of 'in' or 'ref readonly'")]
    [InlineData("foreach (int i in l) { l.Add(i); } return 0;", "SS202 'l' ")]
    [InlineData("foreach (int i in l) { l[0] = i; } return 0;", "SS202 'l' ")]
    [InlineData("foreach (int i in l) { l = new(); } return 0;", "SS208 'l' ")]
    [InlineData("var m = l; return l.Count;", "SS200 'l' ")]
    [InlineData("List<int>? m = null; return m.Count;", "SS212 'm' ")]
    [InlineData("int[] a = l; return 0;", "CS0029")]
    [InlineData("SafeSharp.Library.Failure.EmptyCollection(); return 0;", "CS0122")]
    public void Rejects(string body, string expected)
    {
        var errors = Compile("return F(new List<int>());", $"static int F(List<int> l) {{ {body} }}").Diagnostics.Where(d => d.Severity == IR.DiagnosticSeverity.Error).Select(d => $"{d.Code} {d.Message}").ToArray();

        Assert.Contains(errors, e => expected.StartsWith("CS", StringComparison.Ordinal) ? expected.Split('|').Any(e.StartsWith) : e.StartsWith(expected, StringComparison.Ordinal));
    }

    /// <summary>Names alone do not make a type one of .NET, nor one of the library.</summary>
    [Fact]
    public void Types_of_the_program_with_the_same_names_are_types_of_the_program()
    {
        var result = RoslynFrontend.Compile("p.cs", """
            namespace System.Collections.Generic { sealed class Stack<T> where T : unmanaged { public int Count => 7; } }
            namespace SafeSharp.Library { static class Failure { public static void EmptyCollection() { } } }
            namespace Own { static class Math { public static int Abs(int x) => x; } }
            static class Program
            {
                static int Main()
                {
                    SafeSharp.Library.Failure.EmptyCollection();
                    var queue = new System.Collections.Generic.Queue<int>();
                    return new System.Collections.Generic.Stack<int>().Count + Own.Math.Abs(1) + queue.Count;
                }
            }
            """);

        var program = result.Program!.Program;
        Assert.Contains(program.Methods, m => m.Name == "SafeSharp.Library.Failure.EmptyCollection()");
        Assert.DoesNotContain("fail", string.Join('\n', MirPrinter.Print(program).Split('\n').Where(l => !l.Contains("Failure", StringComparison.Ordinal))), StringComparison.Ordinal);
        Assert.Contains(program.Methods, m => m.Name == "System.Collections.Generic.Queue<int>.get_Count()");
        Assert.Empty(program.Classes.Single(c => c.Name == "System.Collections.Generic.Stack<int>").Fields);
    }

    /// <summary>
    /// No output shows a hash value: the order of a loop does not depend on it. A hash that ignored a field would
    /// only put more keys into one chain, so this test reads the MIR.
    /// </summary>
    [Fact]
    public void The_hash_of_a_struct_mixes_every_field()
    {
        var result = RoslynFrontend.Compile("p.cs", """
            using System.Collections.Generic;
            struct Cell { public int X; public long Y; public bool IsUsed; public char Mark; }
            static class Program
            {
                static int Main()
                {
                    var cells = new HashSet<Cell>();
                    cells.Add(new Cell { X = 1, Y = 2 });
                    return cells.Count;
                }
            }
            """);

        var text = MirPrinter.Print(result.Program!.Program);
        int start = text.IndexOf("fn SafeSharp.Library.Table<Cell>.Grow(", StringComparison.Ordinal);
        int end = text.IndexOf("\nfn ", start + 1, StringComparison.Ordinal);
        var chainOf = text[start..(end < 0 ? text.Length : end)];

        Assert.Equal(new[] { "0", "1", "2", "3" }, System.Text.RegularExpressions.Regex.Matches(chainOf, @"copy \*_\d+\.\d+\[_\d+\]\.(\d+)\b").Select(m => m.Groups[1].Value).Distinct().Order());
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Count(chainOf, "const 18397679294719823053 u64"));
    }

    private static FrontendResult Compile(string body, string member = "") => RoslynFrontend.Compile(
        "p.cs", $"using System; using System.Collections.Generic; static class Program {{ static int Main() {{ {body} }} {member} }}");
}
