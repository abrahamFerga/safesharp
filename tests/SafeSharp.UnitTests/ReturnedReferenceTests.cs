using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Methods, properties and indexers that return references, see ADR-0025, through the frontend and all analyses.</summary>
public class ReturnedReferenceTests
{
    private const string Prelude = """
        sealed class Box {
        public int Value; public Box? Next; public int[] Items = new int[3];
        public ref int Slot() => ref Value;
        public ref readonly int View() => ref Value;
        public ref int At(int i) => ref Items[i];
        public ref int this[int i] => ref Items[i];
        public ref int Current => ref Value;
        public ref Box? Last() { ref Box? r = ref Next; while (r != null) { r = ref r.Next; } return ref r; }
        }
        struct Pair { public int A; public int B; }
        static class Program {
        static ref int First(ref int a, scoped ref int b) { b = a; return ref a; }
        static ref int Either(bool c, ref int a, ref int b) { if (c) { return ref a; } return ref b; }
        static ref readonly int Larger(in int a, in int b) { if (a > b) { return ref a; } return ref b; }
        static ref int Second(ref Pair p) => ref p.B;
        static ref int ValueOf(ref Box b) => ref b.Value;
        static ref int Element(ref int[] items, int i) => ref items[i];
        static ref int Again(ref int a, ref int b) => ref Either(false, ref First(ref a, ref b), ref b);
        static ref Box? Find(ref Box? slot, int key) { if (slot == null || slot.Value == key) { return ref slot; } return ref Find(ref slot.Next, key); }
        static int Add(ref int t, int v) { t = t + v; return t; }
        static int Take(Box b) => b.Value;
        static ref readonly Box Look(ref Box b) => ref b;
        static int Main() { int x = 1; var b = new Box(); return F(new Box(), 2, true, ref x, ref b); }
        static int F(Box p, int n, bool c, ref int r, ref Box q) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static FrontendResult Compile(string body, string members = "") =>
        RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}");

    private static CompilerDiagnostic[] Errors(string body, string members = "") =>
        [.. Compile(body, members).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    [Theory]

    // The result is a place: read, assigned, changed, borrowed again and passed on.
    [InlineData("return First(ref n, ref r);")]
    [InlineData("First(ref n, ref r) = 5; return n;")]
    [InlineData("First(ref n, ref r)++; First(ref n, ref r) += 2; return n;")]
    [InlineData("ref int a = ref First(ref n, ref r); a = 3; return n;")]
    [InlineData("ref readonly int a = ref First(ref n, ref r); return a + n;")]
    [InlineData("return Add(ref First(ref n, ref r), 1) + n;")]
    [InlineData("ref int a = ref Again(ref n, ref r); a = 2; return n + r;")]
    [InlineData("var pair = new Pair(); ref int a = ref Second(ref Same(ref pair)); a = 2; return pair.B;", "static ref Pair Same(ref Pair p) => ref p;")]

    // A scoped argument is not borrowed by the result.
    [InlineData("ref int a = ref First(ref n, ref r); r = 2; a = 3; return r;")]

    // The loans end with the last use of the result.
    [InlineData("ref int a = ref Either(c, ref n, ref r); a = 3; n = 4; return r + n;")]
    [InlineData("int v = First(ref n, ref r); n = v + 1; return n;")]
    [InlineData("ref readonly int a = ref Larger(in n, in r); int v = a; n = v; return n;")]

    // A 'ref readonly' result can be read, also behind it.
    [InlineData("return Look(ref q).Value + Look(ref q).Items[1] + (Look(ref q).Next == null ? 0 : 1);")]

    // Objects lend their parts.
    [InlineData("p.Slot() = 3; return p.View() + p.Slot();")]
    [InlineData("ref int a = ref p.Slot(); a = 3; return Take(p);")]
    [InlineData("p[1] = 4; p.Current = 2; p.At(2)++; return p[1] + p.Current;")]
    [InlineData("ref int a = ref p[0]; ref int b = ref q[0]; a = b; return a;")]
    [InlineData("ref int a = ref ValueOf(ref q); a = 1; q = new Box(); return q.Value;")]
    [InlineData("ref Box? last = ref p.Last(); last = new Box(); return 0;")]
    [InlineData("ref Box? slot = ref Find(ref p.Next, 3); if (slot != null) { slot.Value = 4; } return 0;")]

    // A temporary object lives until the end of the statement, or of the block if a reference keeps it.
    [InlineData("return new Box().Slot() + new Box()[1];")]
    [InlineData("ref int a = ref new Box().Slot(); a = 3; return a;")]

    // Returning what a reference parameter refers to, or a part of it.
    [InlineData("return 0;", "static ref int Pass(ref int a) { ref int b = ref a; return ref b; }")]
    [InlineData("return 0;", "static ref int Pass(ref Box a) { ref Box b = ref a; return ref b.Next!.Value; }")]
    [InlineData("return 0;", "static ref int Pass(ref Pair a, ref Pair b, bool c) { if (c) { return ref Second(ref a); } return ref b.A; }")]
    [InlineData("return 0;", "static ref readonly int Pass(in Box a) => ref a.Items[0];")]
    [InlineData("return 0;", "static ref int Pass(ref Box? a) { if (a == null) { a = new Box(); } return ref a.Value; }")]
    [InlineData("return 0;", "static ref int Pass(ref Box a, scoped ref Box b) { ref Box? c = ref a.Next; while (c != null) { c = ref c.Next; } return ref a.Value; }")]

    // Polonius accepts this, and the borrow checker of Rust today does not: the loan of the first call only matters if it
    // is returned.
    [InlineData("return 0;", "static ref Box? Pass(ref Box? a) { ref Box? b = ref Find(ref a, 1); if (b != null) { return ref b; } return ref a; }")]
    public void Accepts(string body, string members = "")
    {
        Assert.Empty(Errors(body, members));
        Assert.NotNull(Compile(body, members).Program);
    }

    [Theory]

    // The result borrows every argument that is not scoped.
    [InlineData("ref int a = ref First(ref n, ref r); n = 2; a = 3; return n;", "SS208 n = 2")]
    [InlineData("ref int a = ref Either(c, ref n, ref r); r = 2; a = 3; return n;", "SS208 r = 2")]
    [InlineData("ref int a = ref Either(c, ref n, ref r); ref int b = ref Either(c, ref n, ref r); a = 3; return b;", "SS202 n, ref r); a", "SS202 r); a")]
    [InlineData("ref readonly int a = ref Larger(in n, in r); n = 1; return a;", "SS208 n = 1")]
    [InlineData("ref int a = ref Again(ref n, ref r); r = 2; a = 3; return n;", "SS208 r = 2")]
    [InlineData("return Add(ref First(ref n, ref r), n);", "SS208 n);")]
    [InlineData("ref int a = ref First(ref n, ref n); a = 3; return n;", "SS202 n); a")]

    // A 'ref readonly' result protects everything behind it, as 'in' does (ADR-0009).
    [InlineData("Look(ref q).Value++; return 0;", "SS209 Look(ref q).Value")]
    [InlineData("Look(ref q).Next!.Value = 1; return 0;", "SS209 Look(ref q).Next!.Value")]
    [InlineData("Look(ref q).Items[0]++; return 0;", "SS209 Look(ref q).Items[0]")]
    [InlineData("var x = Look(ref q).Next; return 0;", "SS209 Look(ref q).Next")]
    [InlineData("Look(ref q).Slot() = 2; return 0;", "SS209 Look(ref q)")]

    // And the whole object that lends a part of itself.
    [InlineData("ref int a = ref p.Slot(); Take(p); a = 3; return 0;", "SS201 p); a")]
    [InlineData("ref int a = ref p[0]; p.Next = null; a = 3; return 0;", "SS208 p.Next")]
    [InlineData("ref readonly int a = ref p.View(); p.Value = 1; return a;", "SS208 p.Value")]
    [InlineData("ref int a = ref ValueOf(ref q); q = new Box(); a = 1; return 0;", "SS208 q = new")]
    [InlineData("ref int a = ref p.Current; ref int b = ref p.Slot(); a = b; return 0;", "SS202 p.Slot")]

    public void Rejects(string body, params string[] expected) => Assert.Equal(expected, Locations(body, "", expected));

    [Theory]

    // C# accepts these, because the objects are on the heap. In SafeSharp the method owns them and frees them, or the
    // caller lends them only for the call.
    [InlineData("static ref int Bad() { var b = new Box(); return ref b.Value; }", "SS203 b.Value")]
    [InlineData("static ref int Bad(Box b) => ref b.Value;", "SS203 b.Value")]
    [InlineData("static ref int Bad(int[] a) => ref a[0];", "SS203 a[0]")]
    [InlineData("static ref int Bad() { var a = new int[2]; return ref a[1]; }", "SS203 a[1]")]
    [InlineData("static ref int Bad(scoped ref Box b) => ref b.Value;", "SS203 b.Value")]
    [InlineData("static ref int Bad(scoped ref Box b) { ref int v = ref b.Value; return ref v; }", "SS203 v;")]
    [InlineData("static ref readonly int Bad(scoped in Box b) => ref b.Items[0];", "SS203 b.Items")]
    [InlineData("static ref int Bad() => ref new Box().Value;", "SS203 new Box()")]
    [InlineData("static ref int Bad() => ref new Box().Slot();", "SS203 new Box().Slot()")]
    [InlineData("static ref int Bad(Box b) => ref b.Slot();", "SS203 b.Slot()")]
    [InlineData("static ref int Bad(ref Box a, Box b, bool c) { if (c) { return ref a.Value; } return ref b.Value; }", "SS203 b.Value")]
    [InlineData("static ref int Bad(ref Box a, scoped ref Box b) => ref Either(true, ref a.Value, ref b.Value);", "SS203 Either")]
    public void Rejects_references_that_outlive_their_places(string members, params string[] expected) =>
        Assert.Equal(expected, Locations("return 0;", members, expected));

    [Theory]
    [InlineData("static ref int Bad(Box b) => ref b.Value;",
        "'b.Value' cannot be returned by reference, because 'b' belongs to the method and ends with it")]
    [InlineData("static ref int Bad(scoped ref Box b) => ref b.Value;",
        "'b.Value' cannot be returned by reference, because the caller lends 'b' only for the call: the parameter is scoped")]
    [InlineData("static ref int Bad() => ref new Box().Value;",
        "this place cannot be returned by reference, because it is in a temporary object that belongs to the method and ends with it")]
    [InlineData("static ref int Bad(scoped ref Box b) { ref int v = ref b.Value; return ref v; }",
        "'v' cannot be returned by reference, because the caller lends 'b' only for the call: the parameter is scoped")]
    public void Explains_why_a_reference_cannot_be_returned(string members, string expected) =>
        Assert.Equal(expected, Assert.Single(Errors("return 0;", members)).Message);

    /// <summary>Reading an owner through a reference that a call returns moves it out of an existing object.</summary>
    [Fact]
    public void Names_the_place_behind_a_returned_reference() => Assert.StartsWith(
        "the object that the call returns by reference is moved here, so it must be assigned again",
        Assert.Single(Errors("var last = p.Last(); return 0;")).Message,
        StringComparison.Ordinal);

    /// <summary>The location of each diagnostic, as the start of the code at it or the message for other lines.</summary>
    private static IEnumerable<string> Locations(string body, string members, string[] expected) => Errors(body, members).Select((d, i) =>
    {
        string line = d.Span!.StartLine == FirstLine ? body : d.Span.StartLine == FirstLine + 2 ? members : "";
        string text = line.Length > 0 ? line[(d.Span.StartColumn - 1)..] : d.Message;
        string wanted = i < expected.Length && expected[i].Contains(' ', StringComparison.Ordinal) ? expected[i][(expected[i].IndexOf(' ', StringComparison.Ordinal) + 1)..] : "";
        return wanted.Length == 0 ? d.Code : $"{d.Code} {(text.StartsWith(wanted, StringComparison.Ordinal) ? wanted : text)}";
    });
}
