using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Iterators and loops over types of the program, see ADR-0053. The fixtures have complete programs, with .NET as judge.</summary>
public class IteratorTests
{
    private const string Types = """
        sealed class Box { public int V; public Box? Next; }
        sealed class Counter { public int N; public IEnumerable<int> Up(int end) { while (N < end) { N++; yield return N; } } }
        """;

    private const string Members = """
        static IEnumerable<int> Two(int n) { yield return n; yield return n + 1; }
        static IEnumerable<Box> All(List<Box> list) { foreach (var b in list) { yield return b; } }
        static int Sum(IEnumerable<int> s) { int sum = 0; foreach (int x in s) { sum += x; } return sum; }
        """;

    private static FrontendResult Compile(string members, string body, string types = "") =>
        RoslynFrontend.Compile("test.cs", $"using System; using System.Collections; using System.Collections.Generic; {Types} {types} static class Program {{ {Members} {members} static void Main() {{ {body} }} }}");

    private static string[] Errors(string members, string body, string types = "") =>
        [.. Compile(members, body, types).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => $"{d.Code} {d.Message}")];

    private static MirProgram Mir(string members, string body)
    {
        var result = Compile(members, body);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        return result.Program!.Program;
    }

    [Fact]
    public void An_iterator_is_a_part_of_the_method_with_the_loop()
    {
        var program = Mir("", "foreach (int x in Two(1)) { Console.WriteLine(x); }");

        var main = Assert.Single(program.Methods, m => m.Name.StartsWith("Program.", StringComparison.Ordinal));
        Assert.Equal(2, main.Locals.Count(l => l.Name == "x")); // One copy of the body for each 'yield return'.
        Assert.Single(main.Locals, l => l.Name == "n");
    }

    [Theory]
    [InlineData("Sum(Two(1)); Sum(Two(2));", 1)]
    [InlineData("Sum(Two(1)); Sum(new int[1]);", 2)]
    [InlineData("Sum(new int[1]); Sum(new List<int>()); Sum(new Dictionary<int, int>().Keys); Sum(new Dictionary<int, int>().Values);", 4)]
    public void A_method_has_one_copy_for_each_kind_of_sequence(string body, int copies) =>
        Assert.Equal(copies, Mir("", body).Methods.Count(m => m.Name.StartsWith("Program.Sum(", StringComparison.Ordinal)));

    [Fact]
    public void Copies_of_a_loop_are_limited()
    {
        string yields = string.Concat(Enumerable.Repeat("yield return 1; ", 11));
        string loops = string.Concat(Enumerable.Range(0, 3).Select(i => $"foreach (int x{i} in Many()) "));

        Assert.StartsWith("SS103 'Main' needs more than 1000 copies of its loops", Assert.Single(Errors($"static IEnumerable<int> Many() {{ {yields} }}", loops + "{ }")));
    }

    [Fact]
    public void An_error_in_a_loop_is_reported_once_for_all_its_copies() =>
        Assert.StartsWith("SS200 'b' no longer owns an object", Assert.Single(Errors("static void Eat(Box b) { }", "foreach (int x in Two(1)) { var b = new Box(); Eat(b); Console.WriteLine(b.V); }")));

    [Fact]
    public void The_body_of_a_loop_without_rounds_is_lowered() =>
        Assert.Single(Mir("static IEnumerable<int> None() { yield break; }", "foreach (int x in None()) { Console.WriteLine(x); }").Methods.Single(m => m.Name.StartsWith("Program.Main", StringComparison.Ordinal)).Locals, l => l.Name == "x");

    [Theory]
    [InlineData("SS204", "var b = new Box(); foreach (int x in new int[2]) { Eat(b); }")]
    [InlineData("SS200", "var b = new Box(); foreach (int x in Two(1)) { Eat(b); }")]
    [InlineData("SS202", "var c = new Counter(); foreach (int x in c.Up(3)) { Change(ref c); }")]
    [InlineData("SS208", "var c = new Counter(); var up = c.Up(3); c.N = 1; Sum(up);")]
    [InlineData("SS202", "var c = new Counter(); Both(c.Up(3), c.Up(4));")]
    [InlineData("SS201", "var list = new List<Box>(); foreach (var b in All(list)) { Take(list); Console.WriteLine(b.V); break; }")]
    [InlineData("SS210", "var list = new List<Box>(); foreach (var b in All(list)) { Eat(b); }")]
    [InlineData("SS209", "var list = new List<Box>(); foreach (var b in All(list)) { b.V = 1; }")]
    [InlineData("SS212", "foreach (Box b in Maybe()) { }")]
    [InlineData("SS212", "Sum(Perhaps()!);")]
    [InlineData("SS212", "List<int>? list = Perhaps(); IEnumerable<int> s = list!; Sum(s);")]
    [InlineData("SS212", "List<int>? list = Perhaps(); Sum(list);")]
    [InlineData("SS212", "foreach (var b in Maybe()) { Console.WriteLine(b.V); }")]
    public void The_loop_follows_the_rules_of_ownership(string code, string body)
    {
        const string more = """
            static void Eat(Box b) { } static void Take(List<Box> l) { } static void Change(ref Counter c) { }
            static int Both(IEnumerable<int> a, IEnumerable<int> b) => Sum(a) + Sum(b);
            static IEnumerable<Box?> Maybe() { yield return null; }
            static List<int>? Perhaps() => null;
            """;

        Assert.All(Errors(more, body), e => Assert.StartsWith(code, e));
        Assert.NotEmpty(Errors(more, body));
    }

    [Theory]
    [InlineData("static IEnumerable<int> F() => Two(1);", "")]
    [InlineData("static IEnumerable F() { yield return 1; }", "")]
    [InlineData("static IEnumerator<int> F() { yield return 1; }", "")]
    [InlineData("static int F(IEnumerable<int> s = null!) => 0;", "")]
    [InlineData("static int F(in IEnumerable<int> s) => 0;", "")]
    [InlineData("static int F(IEnumerable<object> s) => 0;", "")]
    [InlineData("static int F(IEnumerable<IEnumerable<int>> s) => 0;", "")]
    [InlineData("static int F(params IEnumerable<int> s) => 0;", "")]
    [InlineData("", "IEnumerable<int> s; s = Two(1);")]
    [InlineData("", "IEnumerable<int> s = null!;")]
    [InlineData("", "var l = new List<IEnumerable<int>>();")]
    [InlineData("", "Console.WriteLine(Two(1) == Two(1));")]
    [InlineData("", "Console.WriteLine($\"{Two(1)}\");")]
    [InlineData("", "Two(1);")]
    [InlineData("", "foreach (long x in Two(1)) { }")]
    [InlineData("static int F(IEnumerable<long> s) => 0;", "F(new List<long>()); foreach (var x in (IEnumerable<int>)new int[1]) { } object o = Two(1);")]
    [InlineData("static IEnumerable<int> Zero() { yield return 0; } static IEnumerable<int> F(int n) { if (n > 0) { foreach (int x in F(n - 1)) { yield return x; } } }", "")]
    [InlineData("static IEnumerable<int> F(IEnumerable<int> s) { foreach (int x in F(s)) { yield return x; } }", "Sum(F(Two(1)));")]
    public void Other_uses_of_a_sequence_are_not_supported(string members, string body)
    {
        var errors = Errors(members, body);

        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.True(e.StartsWith("SS100", StringComparison.Ordinal) || e.StartsWith("SS206", StringComparison.Ordinal), e));
    }

    [Theory]
    [InlineData("sealed class E { public int Current => 1; public bool MoveNext() => false; } struct S { public int N; public E GetEnumerator() { N++; return new E(); } }", "declare it 'readonly'")]
    [InlineData("sealed class E { public int Current => 1; public bool MoveNext() => false; } sealed class S { public E? GetEnumerator() => null; }", "an enumerator of type 'E?'")]
    [InlineData("sealed class S : IEnumerable<int> { IEnumerator<int> IEnumerable<int>.GetEnumerator() { yield return 1; } IEnumerator IEnumerable.GetEnumerator() => null!; }", "SS100")]
    public void An_unusual_enumerator_is_rejected(string types, string expected) =>
        Assert.Contains(Errors("", "var s = new S(); foreach (int x in s) { }", types), e => e.Contains(expected, StringComparison.Ordinal));
}
