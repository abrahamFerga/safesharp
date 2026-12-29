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

    /// <summary>The method that has the copies is the one with the outermost loop, also if an iterator has the loop that is too much.</summary>
    [Theory]
    [InlineData(11, "foreach (int a in Many()) foreach (int b in Many()) foreach (int c in Many()) { }")]
    [InlineData(11, "foreach (int a in Same(Same(Many()))) foreach (int b in Many()) foreach (int c in Many()) { }")]
    [InlineData(2, "foreach (int a in D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(Many()))))))))))))))))))))))))))))))) { }")]
    [InlineData(0, "foreach (int a in D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(D(Many()))))))))))))))))))))))))))))))) { }")]
    public void Copies_of_a_loop_are_limited(int yields, string body)
    {
        string members = $$"""
            static IEnumerable<int> Many() { {{string.Concat(Enumerable.Repeat("yield return 1; ", yields))}} yield break; }
            static IEnumerable<int> Same(IEnumerable<int> s) { foreach (int x in s) { yield return x; } }
            static IEnumerable<int> D(IEnumerable<int> s) { foreach (int x in s) { yield return x; } foreach (int x in s) { yield return x; } }
            """;

        Assert.StartsWith("SS103 'Program.Main()' needs more than 1000 copies of", Assert.Single(Errors(members, body)));
    }

    [Fact]
    public void The_size_of_all_copies_is_limited()
    {
        string members = $"static IEnumerable<int> Many() {{ {string.Concat(Enumerable.Repeat("yield return 1; ", 100))} }}";
        string calls = string.Concat(Enumerable.Repeat("Console.WriteLine($\"{x} {x + 1}\"); ", 40));

        Assert.StartsWith("SS103 'Program.Main()' gets too large", Assert.Single(Errors(members, $"foreach (int x in Many()) {{ {calls} }}")));
        Assert.Empty(Errors($"{members} static void Print(int x) {{ {calls} }}", "foreach (int x in Many()) { Print(x); }"));
    }

    /// <summary>The first one is near the limit, and compiles on the stack that the compiler has.</summary>
    [Theory]
    [InlineData(27, 200, true)]
    [InlineData(60, 200, false)]
    [InlineData(1_500, 1, false)]
    public void Iterators_inside_each_other_are_limited(int iterators, int blocks, bool isSupported)
    {
        string members = "static IEnumerable<int> F0() { yield return 1; }" + string.Concat(Enumerable.Range(1, iterators).Select(i =>
            $"static IEnumerable<int> F{i}() {{ foreach (int x in F{i - 1}()) {new string('{', blocks)} yield return x; {new string('}', blocks)} }}\n"));
        var errors = Errors(members, $"foreach (int x in F{iterators}()) {{ }}");

        if (isSupported)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.StartsWith("SS103 'Program.Main()' goes through iterators inside each other with more than", Assert.Single(errors));
        }
    }

    [Fact]
    public void An_error_in_a_loop_is_reported_once_for_all_its_copies() =>
        Assert.StartsWith("SS200 'b' no longer owns an object", Assert.Single(Errors("static void Eat(Box b) { }", "foreach (int x in Two(1)) { var b = new Box(); Eat(b); Console.WriteLine(b.V); }")));

    [Fact]
    public void An_error_in_a_used_iterator_is_reported_once() =>
        Assert.StartsWith("SS200 'b' no longer owns an object", Assert.Single(Errors("static void Eat(Box b) { } static IEnumerable<int> Bad() { var b = new Box(); Eat(b); yield return b.V; }", "foreach (int x in Bad()) { } Sum(Bad());")));

    [Fact]
    public void An_error_that_only_one_sequence_causes_names_its_iterator() =>
        Assert.EndsWith(
            "; only with the sequence of 'Counter.Up(int)'",
            Assert.Single(Errors("static int Twice(IEnumerable<int> s) { int n = 0; foreach (int x in s) { foreach (int y in s) { n++; } } return n; }", "var c = new Counter(); Twice(Two(1)); Twice(c.Up(2));")));

    /// <summary>What a loop can move does not depend on the code of the iterator, but a way out after it does count.</summary>
    [Theory]
    [InlineData("var b = new Box(); foreach (int x in Two(1)) { Eat(b); break; }")]
    [InlineData("var b = new Box(); foreach (int x in Two(1)) { if (x == 2) { Eat(b); return; } }")]
    [InlineData("var b = new Box(); foreach (int x in Two(1)) { Eat(b); b = new Box(); }")]
    [InlineData("foreach (int x in Two(1)) { var b = new Box(); Eat(b); }")]
    public void A_loop_can_move_an_object_if_no_other_round_needs_it(string body) => Assert.Empty(Errors("static void Eat(Box b) { }", body));

    /// <summary>Every copy of the body is a statement more that binds the span.</summary>
    [Theory]
    [InlineData("Span<int> s = a; foreach (int x in Two(1)) { s[0] = x; s = s.Slice(1); } s[0] = 3; a[0] = 4;")]
    [InlineData("ReadOnlySpan<int> s = default; foreach (int x in Two(1)) { s = a.AsSpan(x); if (s.Length == 1) { break; } } Console.WriteLine(s[0]); a[0] = 4;")]
    [InlineData("ReadOnlySpan<int> s = a; foreach (int x in Two(1)) { s = a; Console.WriteLine(s[0]); a[0] = x; s = a; } Console.WriteLine(s[0]);")]
    [InlineData("foreach (int x in Two(1)) { var b = new int[2]; Span<int> s = b; s[0] = x; }")]
    public void A_loop_can_bind_a_span_in_each_round(string body) => Assert.Empty(Errors("", "var a = new int[4]; " + body));

    [Fact]
    public void An_iterator_through_itself_is_rejected_also_if_nothing_uses_it() =>
        Assert.Equal(2, Errors("static IEnumerable<int> A(int n) { foreach (int x in B(n)) { yield return x; } } static IEnumerable<int> B(int n) { foreach (int x in A(n)) { yield return x; } }", "")
            .Count(e => e.StartsWith("SS100", StringComparison.Ordinal) && e.Contains("in its own code", StringComparison.Ordinal)));

    [Fact]
    public void The_body_of_a_loop_without_rounds_is_checked_and_not_compiled() =>
        Assert.DoesNotContain(Mir("static IEnumerable<int> None() { yield break; }", "foreach (int x in None()) { Console.WriteLine(x); }").Methods.SelectMany(m => m.Name.StartsWith("Program.", StringComparison.Ordinal) ? m.Locals : []), l => l.Name == "x");

    [Theory]
    [InlineData("SS204", "var b = new Box(); foreach (int x in new int[2]) { Eat(b); }")]
    [InlineData("SS204", "var b = new Box(); foreach (int x in Two(1)) { Eat(b); }")]
    [InlineData("SS204", "var b = new Box(); foreach (int x in One()) { Eat(b); }")]
    [InlineData("SS204", "var b = new Box(); foreach (int x in None()) { Eat(b); }")]
    [InlineData("SS204", "var b = new Box(); foreach (int x in One()) { if (x > 1) { Eat(b); } }")]
    [InlineData("SS204", "var b = new Box(); foreach (int x in One()) { Eat(b); break; } Eat(b);")]
    [InlineData("SS200", "foreach (int x in None()) { var b = new Box(); Eat(b); Eat(b); }")]
    [InlineData("SS202", "var c = new Counter(); foreach (int x in c.Up(3)) { Change(ref c); }")]
    [InlineData("SS208", "var c = new Counter(); var up = c.Up(3); c.N = 1; Sum(up);")]
    [InlineData("SS202", "var c = new Counter(); Both(c.Up(3), c.Up(4));")]
    [InlineData("SS201", "var list = new List<Box>(); foreach (var b in All(list)) { Take(list); Console.WriteLine(b.V); break; }")]
    [InlineData("SS210", "var list = new List<Box>(); foreach (var b in All(list)) { Eat(b); }")]
    [InlineData("SS209", "var list = new List<Box>(); foreach (var b in All(list)) { b.V = 1; }")]
    [InlineData("SS203", "ReadOnlySpan<int> s = default; foreach (int[] a in Arrays()) { s = a; } Print(s);")]
    [InlineData("SS203", "var list = new List<int[]>(); ReadOnlySpan<int> s = default; foreach (int[] a in Same(list)) { s = a; } Print(s);")]
    [InlineData("SS203", "ReadOnlySpan<int> s = default; foreach (int[] a in Arrays()) { Print(s); s = a; }")]
    [InlineData("SS203", "ReadOnlySpan<int> s = default; foreach (int x in One()) { Print(s); var a = new int[x]; s = a; }")]
    [InlineData("SS208", "var a = new int[2]; ReadOnlySpan<int> s = default; foreach (int x in None()) { s = a; } a[0] = 1; Print(s);")]
    [InlineData("SS208", "var a = new int[2]; ReadOnlySpan<int> s = default; foreach (int x in One()) { Print(s); s = a; a[0] = 1; }")]
    [InlineData("SS202", "var a = new int[2]; Span<int> s = a; foreach (int x in Same(a)) { s[0] = x; }")]
    [InlineData("SS209", "foreach (int[] a in Arrays()) { a.AsSpan().Sort(); }")]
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
            static IEnumerable<int> One() { yield return 1; } static IEnumerable<int> None() { yield break; }
            static IEnumerable<Box?> Maybe() { yield return null; }
            static IEnumerable<int[]> Arrays() { yield return new int[1]; } static void Print(ReadOnlySpan<int> s) { }
            static IEnumerable<T> Same<T>(IEnumerable<T> s) { foreach (var x in s) { yield return x; } }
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
