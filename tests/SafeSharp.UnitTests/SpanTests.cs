using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Spans through the frontend and all analyses, see ADR-0050.</summary>
public class SpanTests
{
    private const string Prelude = """
        using System; using SafeSharp;
        sealed class Box { public int[] First = new int[2]; public int[] Second = new int[2]; public Span<int> Part() => First; public ReadOnlySpan<int> View => First; }
        sealed class Used {
        private int[] _items = new int[4]; private int[] _others = new int[4]; private int _count = 1;
        public ReadOnlySpan<int> Some => _items.AsSpan(0, _count);
        public ReadOnlySpan<int> More { get { return _items.AsSpan().Slice(1).Slice(1); } }
        public ReadOnlySpan<int> Chosen => _count > 1 ? _items.AsSpan(1) : _others.AsSpan();
        }
        static class Program {
        static int Read(in Used g) => Sum(g.Some) + Sum(g.More) + Sum(g.Chosen);
        static Span<int> Rest(Span<int> s) => s.Slice(1);
        static ReadOnlySpan<int> Longer(ReadOnlySpan<int> s, ReadOnlySpan<int> t) => s.Length > t.Length ? s : t;
        static ReadOnlySpan<int> Second(scoped ReadOnlySpan<int> s, ReadOnlySpan<int> t) => t;
        static int Sum(ReadOnlySpan<int> s) { int t = 0; foreach (int x in s) { t += x; } return t; }
        static int Main() { return F(new int[] { 1, 2, 3 }, new int[] { 4 }, new Box(), 1, true, "abc"); }
        static int F(int[] a, int[] b, Box o, int n, bool c, string text) {

        """;

    private static FrontendResult Compile(string body, string members = "") => RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}");

    private static string[] Errors(string body, string members = "") =>
        [.. Compile(body, members).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code).Distinct()];

    [Theory]

    // Every source of a span.
    [InlineData("Span<int> s = a; ReadOnlySpan<int> r = b; return s[0] + r[0];")]
    [InlineData("return Sum(a) + Sum(a.AsSpan()) + Sum(a.AsSpan(1)) + Sum(a.AsSpan(1, 2)) + Sum(new Span<int>(a)) + Sum(new ReadOnlySpan<int>(a, 1, 1));")]
    [InlineData("return Sum([1, 2]) + Sum([n, 2]) + Sum(new int[n]) + Sum(default) + Sum([]) + Sum(new int[] { 1 }) + Sum(ReadOnlySpan<int>.Empty);")]
    [InlineData("Span<int> s = stackalloc int[4]; Span<int> t = stackalloc[] { 1, n }; return s[0] + t[1];")]
    [InlineData("ReadOnlySpan<char> s = text; ReadOnlySpan<char> t = \"x\"; ReadOnlySpan<byte> u = \"x\"u8; return s.Length + t.Length + u.Length;")]
    [InlineData("Span<int> s = c ? stackalloc int[2] : new int[n]; s[0] = 1; return s[1];")]
    [InlineData("ReadOnlySpan<int> s = c ? a : n > 1 ? b : new int[] { 1 }; return s[0] + a[0] + b[0];")]
    [InlineData("return Sum(o.Part()) + Sum(o.View) + o.First[0];")]

    // A loan ends with the last use of its span, and what is derived from a span lets go of it.
    [InlineData("Span<int> s = a; s[0] = 1; a[0] = 2; Span<int> t = a; t[0] = 3; a = b; return a[0];")]
    [InlineData("Span<int> s = a; Span<int> t = s; t[0] = 1; s[0] = 2; return a[0];")]
    [InlineData("Span<int> s = a; Rest(s)[0] = 1; s[0] = 2; Rest(Rest(s))[0]++; return a[0];")]
    [InlineData("Span<int> s = a; Span<int> t = s.Slice(1); int l = s.Length; t[0] = l; return s[0];")]
    [InlineData("Span<int> s = a; while (s.Length > 0) { s[0] = n; s = s.Slice(1); } a[0] = 1; return a[0];")]
    [InlineData("ReadOnlySpan<int> s = Second(a, b); a[0] = 1; return s[0];")]
    [InlineData("Span<int> s = a; Span<int> t = s; if (c) { s = s; s[0] = 1; } return s[0];")]
    [InlineData("ReadOnlySpan<int> s = a; if (c) { s = b; a[0] = 1; } else { b[0] = 1; } return s[0];")]

    // AsSpan of an array and Slice give a Span. If it becomes a ReadOnlySpan at once, the loan is shared.
    [InlineData("ReadOnlySpan<int> s = a.AsSpan(1); ReadOnlySpan<int> t = a.AsSpan(1).Slice(1); return a[0] + s[0] + t[0];")]
    [InlineData("Span<int> m = a; ReadOnlySpan<int> s = m.Slice(1); int x = m[0]; x += s[0]; m[0] = x; return x;")]
    [InlineData("var g = new Used(); ReadOnlySpan<int> s = g.Some; ReadOnlySpan<int> t = g.More; ReadOnlySpan<int> u = g.Chosen; return s.Length + t.Length + u.Length + Read(in g);")]
    [InlineData("ReadOnlySpan<int> s = a; int[] x = a.AsSpan(1).ToArray(); a.AsSpan(1).CopyTo(b); int l = a.AsSpan(1).Slice(1).Length; foreach (int y in a.AsSpan()) { l += a[0] + y; } return s[0] + x[0] + l;")]
    [InlineData("Span<int> s = c ? a : b; s[0] = 1; Span<int> t = (c ? a : b).AsSpan(1); t[0] = 2; Span<int> u = new Span<int>(c ? a : n > 1 ? b : new int[3], 0, 1); u[0] = 3; return a[0] + b[0];")]

    // One way can be nothing.
    [InlineData("Span<int> s; s = c ? new int[] { 3 } : default; Span<int> t = c ? null : a; ReadOnlySpan<char> u = c ? text : default; return s.Length + t.Length + u.Length + (c ? a : null).AsSpan(1).Length;")]

    // The bounds can be any expression.
    [InlineData("ReadOnlySpan<char> s = default; if (c) { s = text.AsSpan(Math.Min(n, text.Length)); s = text.AsSpan(c ? 1 : n, n++); s = text.AsSpan(n -= 1); s = text.AsSpan(text.IndexOf('b')); s = text.AsSpan(a[0]); } return s.Length;")]

    // A statement without braces has a scope as well.
    [InlineData("int t = 0; if (c) t = Sum(new int[n]); else t = Sum(new int[2]); while (t < 3) t += Sum(new int[] { n, n }); for (int i = 0; i < 2; i++, t += Sum(new int[n])) t++; return t;")]

    // Parts without a common element.
    [InlineData("Spans.Split(a, 1, out var s, out var t); s[0] = t[0]; t[0] = s[0]; return a[0];")]
    [InlineData("Span<int> s = a; Spans.Split(s, 1, out var h, out s); s[0] = h[0]; h[0] = s[0]; return a[0];")]
    [InlineData("Span<int> s = a; while (s.Length > 1) { Spans.Split(s, 1, out var h, out s); h[0] = s[0]; } return a[0];")]
    [InlineData("Spans.Split(a, 1, out _, out Span<int> t); t[0] = 2; return a[0];")]
    public void Is_accepted(string body) => Assert.Empty(Errors(body));

    [Theory]
    [InlineData("Span<int> s = a; Span<int> t = a; s[0] = 1; return t[0];", "SS202")]
    [InlineData("ReadOnlySpan<int> s = a; Span<int> t = a; t[0] = 1; return s[0];", "SS202")]
    [InlineData("Span<int> s = a; Span<int> t = s; s[0] = 1; return t[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = a.AsSpan(1); a[1] = 1; return s[0];", "SS208")]
    [InlineData("Span<int> m = a; ReadOnlySpan<int> s = m.Slice(1); m[1] = 1; return s[0];", "SS208")]
    [InlineData("Span<int> s = a; Span<int> t = s.Slice(1); Span<int> u = s.Slice(0, 1); t[0] = u[0]; return 0;", "SS202")]
    [InlineData("ReadOnlySpan<int> s = Longer(a, b); a[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = Longer(a, b); b[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = Second(a, b); b[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = c ? a : n > 1 ? b : new int[] { 1 }; b[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = a; if (c) { s = b; } a[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = a; if (c) { s = b; } b[0] = 1; return s[0];", "SS208")]

    // Two parts of one object: each statement that binds the span has a loan of its own.
    [InlineData("ReadOnlySpan<int> s = o.First; if (c) { s = o.Second; } o.First[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = o.First; if (c) { s = o.Second; } o.Second[0] = 1; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = o.First; if (c) { s = o.Second; } o.Second = new int[1]; return s[0];", "SS208")]
    [InlineData("ReadOnlySpan<int> s = o.View; o = new Box(); return s[0];", "SS208")]
    [InlineData("Span<int> s = o.Part(); int x = o.First[0]; s[0] = x; return 0;", "SS208")]

    // In a loop, the loan of the round before.
    [InlineData("ReadOnlySpan<int> s = a; while (c) { b[0] = 1; n += s[0]; s = b; } return s[0];", "SS208")]
    [InlineData("Span<int> s = a; Span<int> k = default; while (s.Length > 1) { Spans.Split(s, 1, out var h, out s); if (c) { k = h; } a[0] = 1; } return k.Length + s.Length;", "SS208")]
    [InlineData("Spans.Split(a, 1, out var s, out var t); Spans.Split(a, 2, out var u, out _); s[0] = u[0]; return t[0];", "SS202")]
    [InlineData("Spans.Split(a, 1, out var s, out var t); a = b; return s[0];", "SS208")]

    // What the span refers to has to live as long.
    [InlineData("ReadOnlySpan<int> s = default; if (c) { int[] i = new int[1]; s = i; } return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<int> s = default; if (c) { s = new int[n]; } return s.Length;", "SS203")]
    [InlineData("Span<int> s = default; ref int r = ref a[0]; if (c) { int[] i = new int[1]; s = i; r = ref s[0]; } return r;", "SS100")] // Only the way along a list can be assigned.
    [InlineData("ReadOnlySpan<char> s = default; while (c) { s = n.ToString(); c = false; } return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<char> s = \"none\"; if (c) s = n.ToString(); return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<char> s = \"none\"; if (c) n = 2; else s = n.ToString(); return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<char> s = \"none\"; while (n < 3) s = (n++).ToString(); return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<char> s = \"none\"; for (int i = 0; i < 3; i++, s = i.ToString()) n++; return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<char> s = \"none\"; foreach (int x in a) s = x.ToString(); return s.Length;", "SS203")]

    // In a loop, the owner of the round before was reported already.
    [InlineData("ReadOnlySpan<char> s = default; for (int i = 0; i < 3; i++) { ReadOnlySpan<char> t = i.ToString(); if (t.Length > s.Length) { s = t; } } return s.Length;", "SS203")]
    [InlineData("Span<int> s = default; for (int i = 0; i < 2; i++) { Span<int> t = new int[3]; if (i == 1) { s[0] = 1; } s = t; } return 0;", "SS203")]
    [InlineData("Span<int> s = default; for (int i = 0; i < 3; i++) { s = i > 0 ? s : new int[2].AsSpan(); } return s.Length;", "SS203")]
    [InlineData("ReadOnlySpan<int> s = a; while (n < 2) { ReadOnlySpan<int> t = new Box().View; n += s.Length; s = t; } return 0;", "SS203")]
    [InlineData("Span<int> s = c ? a : b; b[0] = 1; s[0] = 1; return 0;", "SS208")]
    [InlineData("Span<int> s = (c ? a : b).AsSpan(1); a[0] = 1; s[0] = 1; return 0;", "SS208")]

    // Null, and changes through a shared span.
    [InlineData("int[]? m = c ? null : a; ReadOnlySpan<int> s = m; return s.Length;", "SS212")]
    [InlineData("foreach (int x in a.AsSpan()) { a[0] = x; } return 0;", "SS208")]
    public void Is_rejected(string body, string expected) => Assert.Equal([expected], Errors(body));

    [Theory]
    [InlineData("static ReadOnlySpan<int> M(int[] x) => x;", "SS203")]
    [InlineData("static ReadOnlySpan<int> M() { Span<int> x = new int[2]; return x; }", "SS203")]
    [InlineData("static ReadOnlySpan<int> M(bool c, ReadOnlySpan<int> x) { int[] y = { 1 }; ReadOnlySpan<int> r = x; if (c) { r = y; } return r; }", "SS203")]
    [InlineData("static ReadOnlySpan<char> M(string x) => x.AsSpan(1);", "SS203")]
    [InlineData("static Span<int> M(in int[] x) => x;", "SS209")]
    [InlineData("static ReadOnlySpan<int> M(in int[] x) => x;")]
    [InlineData("static Span<int> M(ref int[] x) => x;")]
    [InlineData("static ReadOnlySpan<char> M(in string x) => x.AsSpan(1);")]
    [InlineData("static ReadOnlySpan<char> M(int x) => x == 0 ? \"zero\" : \"more\";")]
    [InlineData("static ReadOnlySpan<int> M => [1, 2];")]
    [InlineData("static ReadOnlySpan<int> M(ReadOnlySpan<int> x) { x = x.Slice(1); return x; }")]
    [InlineData("static ReadOnlySpan<T> M<T>(ReadOnlySpan<T> x) where T : unmanaged => x.Slice(1);")]
    [InlineData("static int M<T>(ReadOnlySpan<T> x) => x.Length;", "SS100")]
    [InlineData("static void M(ref Span<int> x) { }", "SS100")]
    [InlineData("static void M(params ReadOnlySpan<int> x) { }", "SS100")]
    [InlineData("static int M(ReadOnlySpan<int> x) => x[^1];", "SS100")]
    [InlineData("static int M(ReadOnlySpan<int> x) => x[1..].Length;", "SS100")]
    [InlineData("static bool M(ReadOnlySpan<int> x) => x == default;", "SS100")]
    [InlineData("static int M(ReadOnlySpan<Box> x) => x.Length;", "SS100")]
    [InlineData("static ReadOnlySpan<int> M(ReadOnlySpan<int> x) => x.Length switch { 0 => default, _ => x };", "SS100")]
    [InlineData("static int Field = 1; static int M() => Field;", "SS100")]
    [InlineData("static int M => 1;", "SS100")]
    public void Checks_methods(string member, params string[] expected) => Assert.Equal(expected, Errors("return 0;", member));

    /// <summary>The native program needs no code for constants, and reads each element that it was not given.</summary>
    [Fact]
    public void Constants_are_data()
    {
        var result = Compile("return Sum([7, 8]) + Sum([7, 8]) + Sum([9]);");
        Assert.NotNull(result.Program);
        string text = LlvmEmitter.Emit(result.Program, "p.cs", NativeTarget.LinuxX64);
        Assert.Contains("@elements.0 = private constant [2 x i32] [i32 7, i32 8]", text, StringComparison.Ordinal);
        Assert.Contains("@elements.1 = private constant [1 x i32] [i32 9]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("@elements.2", text, StringComparison.Ordinal);
        Assert.DoesNotContain("inbounds", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Slices_are_checked()
    {
        var result = Compile("return Sum(a.AsSpan(n)) + text.AsSpan(n, 1).Length;");
        Assert.NotNull(result.Program);
        string text = LlvmEmitter.Emit(result.Program, "p.cs", NativeTarget.LinuxX64);
        string method = text[text.IndexOf("\ndefine internal i32 @\"Program.F(", StringComparison.Ordinal)..];
        Assert.Equal(2, method[..method.IndexOf("\n}\n", StringComparison.Ordinal)].Split("call void @safesharp_check_slice(").Length - 1);
    }
}
