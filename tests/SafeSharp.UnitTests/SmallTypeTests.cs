using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Tuples, deconstruction, nullable values and record structs, see ADR-0048.</summary>
public class SmallTypeTests
{
    private const string Prelude = """
        using System.Collections.Generic;
        sealed class Node { public int V; public Node? Next; public int[] Data = new int[2]; }
        struct Slot { public Node? N; public int K; }
        struct Money { public int Cents; public static Money operator -(Money a) => a; }
        record struct Size(int W, int H);
        readonly record struct Link(Node? Target, string? Text);
        union Pet(int, bool);
        static class Program {
        static int Main() { return F(null, 1); }
        static (Node, int) Make() => (new Node(), 1);
        static T Same<T>(T value) => value;
        static (int, int) Out(out int x) { x = 1; return (2, 3); }
        static int F(Node? node, int i) {
        var a = new Node(); var b = new Node(); int? n = 1; var pair = (1, 2); var list = new List<Node> { new Node(), new Node() };

        """;

    private static FrontendResult Compile(string body) => RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}} }}");

    [Theory]
    [InlineData("(a, b) = (b, a); return a.V + b.V;")]
    [InlineData("(a.Next, b.Next) = (b.Next, a.Next); return a.V;")]
    [InlineData("(a.Data, i) = (new int[3], 4); return a.Data.Length;")]
    [InlineData("var (x, y) = Make(); (x, _) = Make(); return x.V + y;")]
    [InlineData("(list[0], list[i]) = (list[i], list[0]); return list[0].V;")]
    [InlineData("(Node?, int) t = (null, 1); if (t.Item1 == null) { t.Item1 = a; } return t.Item1.V;")]
    [InlineData("Slot s = default; (s.N, s.K) = (a, 2); var u = s with { K = 3 }; return u.K;")]
    [InlineData("var (target, text) = new Link(a, null); return target == null ? 0 : target.V;")]
    [InlineData("return Same((1, 2)).Item2 + Same<int?>(null) ?? 3;")]
    [InlineData("n ??= i; n += null; return n is > 3 and not 7 or null ? 1 : 0;")]
    [InlineData("return n is int x && x > 0 ? x : n.GetValueOrDefault();")]
    [InlineData("return checked(n + 1) ?? checked((int?)(i * 2L)) ?? throw new System.InvalidOperationException();")]
    [InlineData("return pair == (1, 2) && new Size(1, 2) == new Size(2, 1) ? 1 : 0;")]
    [InlineData("int?[] c = new int?[1]; c[0] ??= n; int r = c[0] ??= 2; r = c[0] ??= 3; return r;")]
    [InlineData("int? none = (int?)null; long? l = (int?)null; var s = (byte?)(int?)null; return l == s ? 1 : 0;")]
    [InlineData("var l = new List<(int, string?)>(); l.Sort(); return (1, i).CompareTo(pair);")]
    [InlineData("Size? s = null; if (s == null) { s = new Size(1, 2); } return s != null ? s.Value.W : 0;")]
    [InlineData("(int, int)? s = null; return s == pair || s == (1, i) || (s, 1) == (null, 1) ? 1 : 0;")]
    [InlineData("int x; x = 7; ((int c, int d), int e) = (Out(out x), x); return c + d + e;")]
    [InlineData("return System.HashCode.Combine(n, pair, new Size(1, 2), 'c', true, (string?)null, 7L, (byte)8);")]
    [InlineData("var s = new HashSet<(int, string)>(); s.Add((1, \"a\")); return s.Count;")]
    public void Accepts(string body)
    {
        var result = Compile(body);

        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()));
        Assert.NotNull(result.Program);
    }

    [Theory]
    // What moves.
    [InlineData("(a, b) = (b, b); return 0;", "SS200", "'b' no longer owns an object")]
    [InlineData("var t = (a, 1); return a.V;", "SS200", "'a' no longer owns an object")]
    [InlineData("var t = (a, 1); var (x, _) = t; return t.Item1.V;", "SS20", "'t")]
    [InlineData("(a, b.V) = (b, 1); return a.V;", "SS20", "'b")]
    [InlineData("(b.V, a) = (1, b); return b.V;", "SS20", "'b")]
    [InlineData("(list[0], a) = (a, list[0]); return 0;", "SS210", "'list[0]' cannot be given away")]
    [InlineData("(list[0], list[F(null, 1)]) = (list[F(null, 1)], list[0]); return 0;", "SS210", "'list[F(null, 1)]' cannot be given away")]
    [InlineData("(a.Data, b.Data) = (b.Data, a.Data); return 0;", "SS210", "'b.Data' cannot be moved")]
    [InlineData("var s = new Slot(); var u = s with { K = 1 }; return s.K;", "SS200", "'s' no longer has a value")]

    // What C# has already loaded.
    [InlineData("(a, a.V) = (new Node(), 1); return a.V;", "SS208", "'a' cannot be assigned")]
    [InlineData("a.Next = new Node(); (a.Next, a.Next!.V) = (null, 1); return a.V;", "SS2", "'a.Next")]

    // Forms.
    [InlineData("int x, y; return ((x, y) = (1, 2)).x;", "SS100", "the value of a deconstruction")]
    [InlineData("return new System.ValueTuple<int, int>(1, 2).Item1;", "SS", "")]
    [InlineData("return new Pet(1) is int ? 1 : (new Pet(1), 1).Item2 + new (Pet, int)[1].Length;", "SS100", "because this tuple has a union")]
    [InlineData("var l = new List<(Node?, int)>(); return 0;", "SS100", "because this tuple has an object or array")]
    [InlineData("var d = new Dictionary<(double, int), int>(); return 0;", "SS100", "the keys must be")]
    [InlineData("var d = new Dictionary<int?, int>(); return 0;", "SS100", "the keys must be")]
    [InlineData("object o = (1, 2); return 0;", "SS100", "type 'object'")]
    [InlineData("return Same((1, \"a\")).Item1;", "SS100", "type argument '(int, string)', because a string in this tuple would start as null")]
    [InlineData("Pet? p = null; return 0;", "SS100", "because 'Pet' is a union; add a case for 'nothing' to it")]
    [InlineData("Slot? s = null; return 0;", "SS100", "because 'Slot' is a struct with an object or array")]
    [InlineData("Money? m = null; var x = -m; return 0;", "SS100", "unary operator 'Minus' for a nullable value in this form")]
    [InlineData("var l = new List<(Size, int)>(); l.Sort(); return 0;", "SS100", "because the elements are not")]
    [InlineData("return (new Size(1, 2), 1).CompareTo((new Size(1, 2), 1));", "SS100", "'CompareTo' of the tuple '(Size, int)'")]
    [InlineData("int q; var ((x, y), z) = (Same((q = 1, 2)), q); return x + y + z;", "SS100", "'q' in a part of a deconstruction")]
    [InlineData("return pair.GetHashCode();", "SS206", "")]
    [InlineData("return n.GetHashCode();", "SS206", "")]
    [InlineData("return n.Equals(1) ? 1 : 0;", "SS", "")]
    [InlineData("return new Size(1, 2).ToString().Length;", "SS100", "'ToString' of the record struct 'Size'")]
    [InlineData("new Size(1, 2).Deconstruct(out var x, out var y); return x;", "SS100", "write 'var (a, b) = value'")]
    [InlineData("return new Link(null, null) == default ? 1 : 0;", "SS100", "comparison of values of the record struct 'Link'")]
    public void Rejects(string body, string code, string message)
    {
        var result = Compile(body);

        Assert.Null(result.Program);
        var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.StartsWith(code, errors[0].Code, StringComparison.Ordinal);
        Assert.Contains(errors, e => e.Message.Contains(message, StringComparison.Ordinal));
        Assert.DoesNotContain(errors, e => e.Code is "SS900" || e.Code.StartsWith("CS", StringComparison.Ordinal));
    }

    /// <summary>Nothing looks at an inner type more than once for each level.</summary>
    [Theory]
    [InlineData("string?")]
    [InlineData("string")]
    [InlineData("Node")]
    [InlineData("int?")]
    public void A_deep_tuple_is_no_problem(string innermost)
    {
        const int depth = 40;
        string type = $"{new string('(', depth)}{innermost}{string.Concat(Enumerable.Repeat(", int)", depth))}";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = RoslynFrontend.Compile("p.cs", $"sealed class Node {{ }} static class Program {{ static int F({type} t) {{ var u = t; return u.Item2; }} static void Main() {{ }} }}");

        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"It took {watch.Elapsed}.");
    }

    /// <summary>The names make no other type, so no code exists twice.</summary>
    [Fact]
    public void Names_make_no_other_type()
    {
        var program = Compile("var x = new List<(int A, int B)>(); x.Add((1, 2)); var y = new List<(int, int)>(); y.Add((1, 2)); (int C, int D) z = y[0]; return x.Count + z.C;").Program!.Program;

        Assert.Single(program.Methods, m => m.Name.Contains("List", StringComparison.Ordinal) && m.Name.Contains(".Add", StringComparison.Ordinal) && m.Name.Contains("(int, int)", StringComparison.Ordinal) | m.Name.Contains("ValueTuple", StringComparison.Ordinal));
    }
}
