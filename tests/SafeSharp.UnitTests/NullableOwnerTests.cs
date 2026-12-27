using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Small programs with owners that can be null, see ADR-0014, through the frontend and all analyses.</summary>
public class NullableOwnerTests
{
    private const string Prelude = """
        sealed class M { public N Always = new N(0); public int[]? Items; public N? Some; }
        sealed class N {
        public int V; public N? L; public N? R; public M? Other;
        public N(int v) { V = v; }
        public void Add(int v) { V = V + v; }
        }
        sealed class Q {
        public N? First; public int[]? Items;
        public int Sum() { int s = 0; foreach (int i in Items!) { s += i; } return s; }
        public bool IsFull() => First != null && null != Items;
        public bool IsEmpty() => First is null || Items is not null;
        public int Last() { ref readonly N? r = ref First; int v = 0; while (r != null) { v = r.V; r = ref r.L; } return v; }
        public N? Take() { var x = First; First = null; return x; }
        public int Wait() { var x = First; if (x == null) { return 0; } while (true) { } }
        public int Walk() { ref N? r = ref First; while (r != null) { r.V = 1; r = ref r.L; } return 0; }
        }
        sealed class P {
        public int V;
        public static bool operator ==(P? x, P? y) => true;
        public static bool operator !=(P? x, P? y) => true;
        }
        static class Program {
        static N? Make() => null;
        static int Use(N n) => n.V;
        static int Eat(N? n) => 0;
        static int Look(in N? n) => 0;
        static int Change(ref N n) { n.V = 1; return 0; }
        static int Clear(ref N n) { n.L = null; n.R = null; return 0; }
        static int Walk(ref N n) { ref N? r = ref n.L; while (r != null) { r.V = 1; r = ref r.L; } return 0; }
        static int Read(ref N n) => n.L != null && n.R is null ? 1 : 0;
        static int Drain(ref M m) { m.Items = null; return 0; }
        static int Set(ref N? n) { n = null; return 0; }
        static int Main() => F(new N(1), new N(2), new M(), null, true);
        static int F(N a, N? b, M m, P? p, bool c) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    [Theory]
    [InlineData("return b.V;", "SS212 1:8 'b' can be null here; compare it with null before, or let the program fail in that case with 'b!', which only works before a member or an index and in foreach")]
    [InlineData("return a.L.V;", "SS212 1:8 'a.L' can be null here; compare it with null before, or let the program fail in that case with 'a.L!', which only works before a member or an index and in foreach")]
    [InlineData("return Use(b!);", "SS212 1:12 this value can be null, but an object is needed here; compare it with null before; '!' only works before a member or an index and in foreach")]
    [InlineData("return Use(b);", "SS212 1:12 this value can be null, but an object is needed here; compare it with null before; '!' only works before a member or an index and in foreach")]
    [InlineData("var x = a.L; return Use(a);",
        "SS200 1:25 the object is incomplete here; 'a.L' was moved at line 1, column 9 and must be assigned again before")]
    [InlineData("if (c) { Eat(a.L); } return Use(a);",
        "SS204 1:33 the object can be incomplete here; 'a.L' was moved at line 1, column 14 and must be assigned again before; to keep it, let the method take it with 'in' or 'ref'")]
    [InlineData("var x = a.L; return Look(in a.L);", "SS200 1:29 'a.L' no longer owns an object; it was moved at line 1, column 9")]
    [InlineData("ref N r = ref a; var x = r.L; return 0;",
        "SS210 1:26 'r.L' is moved here, so it must be assigned again while 'r' refers to it, on every path; to only read the object, let the variable refer to it: 'ref readonly N? x = ref r.L;'")]
    public void Explains_what_is_missing(string body, params string[] expected) =>
        Assert.Equal(expected, Errors(body).Select(d => $"{d.Code} {d.Span!.StartLine - FirstLine + 1}:{d.Span.StartColumn} {Relative(d.Message)}"));

    [Theory]
    // What a comparison proves.
    [InlineData("if (b == null) return b.V; return 0;", "SS212 b.V")]
    [InlineData("if (b != null) { } return b.V;", "SS212 b.V")]
    [InlineData("if (b != null || c) return b.V; return 0;", "SS212 b.V")]
    [InlineData("bool known = b != null; if (known) return b.V; return 0;", "SS212 b.V")]
    [InlineData("if (a.L != null) return a.R.V; return 0;", "SS212 a.R.V")]
    [InlineData("if (p != null) return 1; return p.V;", "SS200 p.V")] // An operator of the program gets the object.
    // What ends a proof.
    [InlineData("if (b != null) { b = Make(); return b.V; } return 0;", "SS212 b.V")]
    [InlineData("if (b != null) { b = null; return b.V; } return 0;", "SS212 b.V")]
    [InlineData("if (a.L != null) { a.L = null; return a.L.V; } return 0;", "SS212 a.L.V")]
    [InlineData("if (a.L != null) { a = new N(1); return a.L.V; } return 0;", "SS212 a.L.V")]
    [InlineData("if (a.L != null) { Clear(ref a); return a.L.V; } return 0;", "SS212 a.L.V")]
    [InlineData("if (b != null) { Set(ref b); return b.V; } return 0;", "SS212 b.V")]
    [InlineData("if (a.L != null) { var x = a.L; if (x == null) { return a.L.V; } } return 0;", "SS212 a.L.V")]
    [InlineData("ref readonly N? r = ref b; if (r != null) { r = ref r.L; return r.V; } return 0;", "SS212 r.V")]
    [InlineData("int s = 0; while (c) { s = b!.V; b = Make(); } if (b != null) { while (c) { s = b.V; b = Make(); } } return s;", "SS212 b.V")]
    // In C#, the value is evaluated before the target is compared with null.
    [InlineData("b!.L = b.R; return 0;", "SS212 b.R")]
    // An exclusive reference to an owner that cannot be null must not lead to one that can, and the other way round.
    [InlineData("return Set(ref a);", "SS212 a)")]
    [InlineData("return Change(ref b);", "SS212 b)")]
    [InlineData("ref N? r = ref b; r = ref r!.Other!.Always; return 0;", "SS100 r = ref")]
    public void Rejects_uses_without_a_proof(string body, params string[] expected) => Assert.Equal(expected, Locations(body, expected));

    [Theory]
    [InlineData("var x = a.L; return a.L == null ? 1 : 2;", "SS200 a.L == null")]
    [InlineData("var x = a.L; var y = a.L; return 0;", "SS200 a.L; return")]
    [InlineData("var x = a.L; a.L!.V = 1; return 0;", "SS200 a.L!.V")]
    [InlineData("Eat(b); return Eat(b);", "SS200 b);")]
    [InlineData("var x = b; return b!.V;", "SS200 b!.V")]
    // A whole object, without one of its parts.
    [InlineData("var x = a.L!.R; var y = a.L; return 0;", "SS200 a.L; return")]
    [InlineData("var x = a.L!.R; ref N? r = ref a.L; return 0;", "SS200 a.L; return")]
    [InlineData("var x = a.L!.R; N y = a; return 0;", "SS200 a; return")]
    // One of several paths, whichever comes first.
    [InlineData("if (c) Eat(a.L); return Look(in a.L);", "SS204 a.L);")]
    [InlineData("if (c) { } else Eat(a.L); return Look(in a.L);", "SS204 a.L);")]
    [InlineData("if (c) Eat(a.L); else Eat(a.L); return Look(in a.L);", "SS200 a.L);")]
    [InlineData("while (c) { Eat(a.L); } return 0;", "SS204 a.L);")]
    // If the moved value is null, then the part is null as well. This is only so for this value.
    [InlineData("var x = a.L; if (b == null) return Use(a); return 0;", "SS200 a);")]
    [InlineData("var x = a.L; if (x != null) return Use(a); return 0;", "SS200 a);")]
    [InlineData("var x = a.L; x = null; if (x == null) return Use(a); return 0;", "SS200 a);")]
    [InlineData("var x = a.L; Set(ref x); if (x == null) return Use(a); return 0;", "SS200 a);")]
    [InlineData("N? x = null; N? y = null; if (c) x = a.L; else y = a.L; if (x == null) return Use(a); return 0;", "SS200 a);")]
    [InlineData("var x = a.L; var y = a.R; if (x == null) return Use(a); return 0;", "SS200 a);")]
    // A place behind a reference must have a value when the reference ends or moves on.
    [InlineData("ref N r = ref a; if (c) { var x = r.L; return 1; } return 0;", "SS210 r.L;")]
    [InlineData("ref N r = ref a; var x = r.L; if (c) r.L = null; return 0;", "SS210 r.L; if")]
    [InlineData("ref N? r = ref b; var x = r!.L; r = ref r.R; return 0;", "SS210 r!.L")]
    [InlineData("ref N? r = ref b; var x = r!.L!.R; r = ref r!.L; r!.R = null; return 0;", "SS210 r!.L!.R", "SS200 r!.L; r!")]
    [InlineData("ref readonly N r = ref a; var x = r.L; return 0;", "SS209 r.L")]
    // An owner that cannot be null has no value that could stay behind.
    [InlineData("N x = m.Always; return 0;", "SS210 m.Always")]
    public void Rejects_uses_of_moved_parts(string body, params string[] expected) => Assert.Equal(expected, Locations(body, expected));

    [Theory]
    [InlineData("ref N? r = ref b; if (b == null) { } r = null; return 0;", "SS208 b == null")]
    [InlineData("ref N? r = ref b; r = ref r!.L; b = null; r = null; return 0;", "SS208 b = null")]
    [InlineData("ref N? r = ref b; ref N? s = ref r!.L; r = ref r.L; s = null; return 0;", "SS202 r.L; s")]
    [InlineData("ref N? r = ref b; ref readonly N? s = ref r!.L; r = ref r.L; return Look(in s);", "SS202 r.L; return")]
    [InlineData("ref N? r = ref a.L; var x = a.L; r = null; return 0;", "SS201 a.L; r")]
    [InlineData("if (b == null) return 0; ref N? r = ref b; int v = Use(b); r = null; return v;", "SS201 b);")]
    [InlineData("ref N r = ref a; N? x = a; r.V = 1; return 0;", "SS201 a; r.V")]
    // C# has already loaded an object that the rest of the expression replaces.
    [InlineData("a.L!.V = Clear(ref a); return 0;", "SS202 a)")]
    [InlineData("a.L!.V += Clear(ref a); return 0;", "SS202 a)")]
    [InlineData("a.L!.Add(Clear(ref a)); return 0;", "SS202 a)")]
    [InlineData("return m.Items![Drain(ref m)];", "SS202 m)")]
    [InlineData("a.L = a; return 0;", "SS200 a.L")]
    // Methods that move out of their object, or lend it for changes.
    [InlineData("var o = new Q(); ref readonly Q q = ref o; var x = q.Take(); return 0;", "SS209 q.Take()")]
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.Walk();", "SS209 q.Walk()")]
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.Wait();", "SS209 q.Wait()")]
    [InlineData("a.L = new N(Use(a)); return 0;", "SS200 a.L")]
    [InlineData("a.L!.L = a.L; return 0;", "SS200 a.L!.L")]
    [InlineData("m.Some!.Other!.Items![Eat(m.Some)] = 1; return 0;", "SS200 m.Some!")]
    public void Rejects_conflicts(string body, params string[] expected) => Assert.Equal(expected, Locations(body, expected));

    [Theory]
    [InlineData("if (b != null) return b.V; return 0;")]
    [InlineData("if (null == b) return 0; return b.V;")]
    [InlineData("if (b is null) return 0; return b.V;")]
    [InlineData("if (c && b is not null) return b.V; return 0;")]
    [InlineData("if (b == null || b.L == null) return 0; return b.L.V;")]
    [InlineData("return b != null ? b.V : 0;")]
    [InlineData("while (b != null) { b = b.L; } return 0;")]
    [InlineData("if (b == null) b = new N(1); return b.V;")]
    [InlineData("a.L = new N(1); return a.L.V;")]
    [InlineData("N? x = a; return x.V;")]
    [InlineData("N? x = new N(1); var y = x; return y.V;")]
    [InlineData("return b!.V + b.V;")]
    [InlineData("if (b != null) { b.Add(1); return b.V; } return 0;")]
    [InlineData("if (a.L != null) { a.R = null; return a.L.V; } return 0;")]
    [InlineData("if (a.L != null) { var x = a.L; return x.V; } return 0;")]
    [InlineData("if (a.L != null) { ref N r = ref a.L; r.V = 1; } return Use(a);")]
    [InlineData("ref N? r = ref b; if (r != null && r.L != null) { r = ref r.L; return r.V; } return 0;")]
    [InlineData("ref N? r = ref b; while (r != null) { r = ref r.L; } r = new N(1); return 0;")]
    [InlineData("var q = new Q(); return q.Wait();")] // Returns only if it has not moved anything.
    // Methods that only look at what they get.
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.Sum();")]
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.IsFull() ? 1 : 0;")]
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.IsEmpty() ? 1 : 0;")]
    [InlineData("var o = new Q(); ref readonly Q q = ref o; return q.Last();")]
    [InlineData("a.L!.V = Walk(ref a); return 0;")]
    [InlineData("a.L!.V = Read(ref a); return 0;")]
    // Moved parts that are assigned again, or that are null in C# as well.
    [InlineData("var x = a.L; a.L = null; return Use(a);")]
    [InlineData("var x = a.L; a = new N(1); return Use(a);")]
    [InlineData("var x = a.L; return a.V + Look(in a.R);")]
    [InlineData("var x = a.L; if (x == null) return Use(a); return 0;")]
    [InlineData("var x = a.L; var y = x; if (y == null) return Use(a); return 0;")]
    [InlineData("N? x; if (c) x = a.L; else x = a.R; if (x == null) return Use(a); return 0;")]
    [InlineData("while (c) { var x = a.L; if (x == null) break; a.L = x.L; } return Use(a);")]
    [InlineData("ref N r = ref a; var x = r.L; r.L = r.R; r.R = x; return 0;")]
    [InlineData("ref N r = ref a; var x = r.L; if (c) r.L = null; else r.L = x; return 0;")]
    [InlineData("ref readonly N r = ref a; return r.L == null ? 1 : r.L.V;")]
    // Changes inside of a loaded object, and evaluation orders that Rust and C# share.
    [InlineData("a.L!.V = Change(ref a); return 0;")]
    [InlineData("a.L!.V += a.L.V; return 0;")]
    [InlineData("m.Items = new int[2]; m.Items[m.Items.Length - 1] += m.Items[0]; return 0;")]
    public void Accepts(string body) => Assert.Empty(Errors(body));

    /// <summary>A constructor can end in several places, each with other fields missing.</summary>
    [Fact]
    public void Missing_fields_are_reported_where_the_constructor_ends()
    {
        var result = RoslynFrontend.Compile("p.cs", """
            sealed class N { public int V; }
            sealed class W
            {
                public N A = new N(); public int[] B;
                public W(int v)
                {
                    var t = A;
                    if (v == 0) { B = new int[1]; return; }
                    A = t;
                    if (v == 1) { return; }
                    B = new int[2];
                    var u = A;
                }
            }
            static class Program { static void Main() { } }
            """);

        var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => (d.Code, d.Span!.StartLine, d.Span.StartColumn));
        Assert.Equal([(DiagnosticCodes.UseAfterMove, 5, 12), (DiagnosticCodes.UseAfterMove, 8, 39), (DiagnosticCodes.UnassignedField, 10, 23)], errors);
    }

    /// <summary>The codes, each with the expected text if the source has it at this location, and otherwise with the actual one.</summary>
    private static IEnumerable<string> Locations(string body, string[] expected) => Errors(body).Select((d, i) =>
    {
        string text = d.Span!.StartLine == FirstLine ? body[(d.Span.StartColumn - 1)..] : d.Message;
        string wanted = i < expected.Length ? expected[i][(expected[i].IndexOf(' ', StringComparison.Ordinal) + 1)..] : "";
        return $"{d.Code} {(wanted.Length > 0 && text.StartsWith(wanted, StringComparison.Ordinal) ? wanted : text)}";
    });

    private static IEnumerable<CompilerDiagnostic> Errors(string body)
    {
        var result = RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}} }}");
        var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.Equal(errors.Length == 0, result.Program is not null);
        return errors;
    }

    private static string Relative(string message) => message.Replace($"line {FirstLine},", "line 1,", StringComparison.Ordinal);
}
