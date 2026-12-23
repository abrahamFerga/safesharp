using Microsoft.CodeAnalysis;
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
        [.. StandardLibrary.Instance.PublicSymbols.Select(s => DocumentationCommentId.CreateDeclarationId(s)!).Order(StringComparer.Ordinal)];

    /// <summary>Also the names of parameters, because a program can use them.</summary>
    [Theory]
    [MemberData(nameof(PublicSymbols))]
    public void Every_public_member_has_the_signature_of_dotnet(string id)
    {
        var ours = StandardLibrary.Instance.PublicSymbols.Single(s => DocumentationCommentId.CreateDeclarationId(s) == id);
        var theirs = Assert.Single(DocumentationCommentId.GetSymbolsForDeclarationId(id, CSharpProgram.Create()));

        Assert.Equal(theirs.ToDisplayString(Signature), ours.ToDisplayString(Signature));
        Assert.Equal((theirs.Kind, theirs.IsStatic, theirs.DeclaredAccessibility), (ours.Kind, ours.IsStatic, ours.DeclaredAccessibility));
    }

    /// <summary>
    /// CS0436: .NET has a type with the same name, and C# chooses the one of the library, as intended. CS1718: a comparison
    /// of a number with itself, which finds NaN.
    /// </summary>
    [Fact]
    public void The_official_compiler_accepts_the_library_with_only_two_kinds_of_warnings() =>
        Assert.Equal(["CS0436", "CS1718"], StandardLibrary.CreateCompilation().GetDiagnostics(TestContext.Current.CancellationToken).Select(d => d.Id).Distinct().Order());

    /// <summary>A program only contains the methods that it uses, so the analyses see all of them only here.</summary>
    [Fact]
    public void The_whole_library_is_a_valid_program()
    {
        string[] files = [.. StandardLibrary.ReadSources().Select(s => s.ToString())];
        string source = string.Concat(files.Select(text =>
        {
            string[] parts = text.ReplaceLineEndings("\n").Split(";\n", 3);
            bool hasUsing = parts[0].StartsWith("using ", StringComparison.Ordinal);
            string name = (hasUsing ? parts[1] : parts[0]).Trim();
            return $"{name} {{ {(hasUsing ? parts[0] + ";" : "")}\n{text[(text.ReplaceLineEndings("\n").IndexOf(name + ";", StringComparison.Ordinal) + name.Length + 1)..]}\n}}\n";
        }));

        var result = RoslynFrontend.Compile("library.cs", source + "static class Program { static void Main() { } }");

        Assert.Empty(result.Diagnostics.Where(d => d.Severity == IR.DiagnosticSeverity.Error));
        string[] methods = [.. result.Program!.Program.Methods.Select(m => m.Name), .. result.OnlyChecked];
        Assert.Contains("System.Collections.Generic.List<int>.RemoveRange(i32,i32)", methods);
        Assert.Contains("System.Math.Round(f64)", methods);
        Assert.True(methods.Length > 90, $"{methods.Length}");
    }

    [Fact]
    public void A_program_contains_only_what_it_uses()
    {
        var program = Compile("var l = new List<byte>(); l.Add(1); return l.Count;").Program!.Program;

        Assert.Equal(
            ["Program.Main()", "System.Collections.Generic.List<byte>..ctor()", "System.Collections.Generic.List<byte>.Add(u8)",
             "System.Collections.Generic.List<byte>.get_Count()", "System.Collections.Generic.List<byte>.Grow(i32)",
             "SafeSharp.Library.Growth.Next(i32,i32)", "System.Collections.Generic.List<byte>.set_Capacity(i32)"],
            program.Methods.Select(m => m.Name));
        Assert.Equal(["System.Collections.Generic.List<byte>"], program.Classes.Select(c => c.Name));
    }

    [Fact]
    public void A_program_without_collections_contains_nothing_of_the_library() =>
        Assert.Equal(["Program.Main()"], Compile("return 1;").Program!.Program.Methods.Select(m => m.Name));

    [Theory]
    [InlineData("l.BinarySearch(1); return 0;", "SS206 'System.Collections.Generic.List<int>.BinarySearch(int)' is not one of the members of the .NET library that SafeSharp supports")]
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
    [InlineData("var p = new KeyValuePair<int, string>(1, \"\"); return 0;", "SS100 not supported: type 'KeyValuePair<int, string>'; the elements of a collection must be")]
    [InlineData("var s = new HashSet<float>(); return 0;", "SS100 not supported: type 'HashSet<float>'; the keys must be integers, bools, chars, enums or structs of these")]
    [InlineData("var s = new HashSet<KeyValuePair<int, double>>(); return 0;", "SS100 not supported: type 'HashSet<KeyValuePair<int, double>>'; the keys must be")]
    [InlineData("var s = new HashSet<string>(); return 0;", "SS100 not supported: type 'HashSet<string>'; the keys must be")]
    [InlineData("var d = new Dictionary<int, List<int>>(); return 0;", "SS100 not supported: type 'Dictionary<int, List<int>>'; the elements of a collection must be")]
    [InlineData("new List<KeyValuePair<int, int>>().Sort(); return 0;", "SS100 not supported: 'System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, int>>.Sort()', because the elements are not")]
    [InlineData("foreach (long k in new Dictionary<int, int>().Keys) { } return 0;", "SS100 not supported: a foreach variable of type 'long' for elements of type 'int'")]
    [InlineData("foreach (var (a, b) in l) { } return 0;", "CS")]
    [InlineData("var d = new Dictionary<int, int>(); foreach (var (a, b, c) in d) { } return 0;", "CS")]
    [InlineData("var d = new Dictionary<int, int>(); foreach (var (a, b) in d) { l = new(); d = new(); } return 0;", "SS208 'd' ")]
    [InlineData("return (int)SafeSharp.Library.Values.Hash(1);", "CS0400|CS0103|CS0234|CS0246")]
    [InlineData("List<string> m = new(); return 0;", "SS100 not supported: type 'List<string>'; the elements of a collection must be numbers, bools, chars, enums, KeyValuePairs or structs of the program")]
    [InlineData("var m = new List<List<int>>(); return 0;", "SS100 not supported: type 'List<List<int>>'; the elements")]
    [InlineData("var m = new Queue<int[]>(); return 0;", "SS100 not supported: type 'Queue<int[]>'; the elements")]
    [InlineData("var m = new Stack<int?>(); return 0;", "SS100 not supported: type 'Stack<int?>'; the elements")]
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
    [InlineData("SafeSharp.Library.Failure.EmptyCollection(); return 0;", "CS0400|CS0103|CS0234|CS0246")]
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
        int start = text.IndexOf("fn SafeSharp.Library.Table<Cell>.ChainOf(", StringComparison.Ordinal);
        int end = text.IndexOf("\nfn ", start + 1, StringComparison.Ordinal);
        var chainOf = text[start..(end < 0 ? text.Length : end)];

        Assert.Equal(new[] { "0", "1", "2", "3" }, System.Text.RegularExpressions.Regex.Matches(chainOf, @"copy _\d+\.(\d+)\b").Select(m => m.Groups[1].Value).Distinct().Order());
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Count(chainOf, "const 18397679294719823053 u64"));
    }

    private static FrontendResult Compile(string body, string member = "") => RoslynFrontend.Compile(
        "p.cs", $"using System; using System.Collections.Generic; static class Program {{ static int Main() {{ {body} }} {member} }}");
}
