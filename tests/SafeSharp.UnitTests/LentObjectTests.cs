using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Methods, properties and indexers that lend an object instead of giving it away, see ADR-0025, through the frontend and
/// all analyses.
/// </summary>
public class LentObjectTests
{
    private const string Prelude = """
        struct Counter { public int X; public void Bump() { X++; } public int Prop { get => X; set => X = value; } }
        sealed class Node {
        public int Value; public Node? Next; public Counter S;
        public int Number { get => Value; set => Value = value; }
        public int Seen { get { Value++; return Value; } set { } }
        public Node(int value, Node? next) { Value = value; Next = next; }
        public Node Self() => this;
        public Node? Following => Next;
        public Node Last() { if (Next == null) { return this; } return Next.Last(); }
        public Node? Find(int value) { if (Value == value) { return this; } if (Next == null) { return null; } return Next.Find(value); }
        public void Grow() { Value++; }
        public int Total() { int s = 0; Node? n = this; while (n != null) { s += n.Value; n = n.Next; } return s; }
        public Node? At(in Chain c, int i) { Value++; ref Node? n = ref c.Head; while (n != null && i > 0) { n = ref n.Next; i--; } return n; }
        }
        sealed class Chain {
        public Node? Head;
        public Node? First() => Head;
        public Node? Second() { var f = First(); if (f == null) { return null; } return f.Next; }
        public Node? this[int i] { get { ref Node? n = ref Head; while (n != null && i > 0) { n = ref n.Next; i--; } return n; } }
        public void Push(int v) { Head = new Node(v, Head); }
        public Node? Touch() { Head!.Value++; return Head; }
        public int[] Numbers = new int[2];
        public int[] Items() => Numbers;
        public Node? Bump(int i) { ref Node? n = ref Head; while (n != null && i > 0) { n.S.Bump(); n = ref n.Next; i--; } return n; }
        public Node? Raise(int i) { ref Node? n = ref Head; while (n != null && i > 0) { ref int v = ref n.Value; v += 100; n = ref n.Next; i--; } return n; }
        public Node? Set(int i) { ref Node? n = ref Head; while (n != null && i > 0) { n.S.Prop = i; n = ref n.Next; i--; } return n; }
        public Node? Later() { var x = First(); ref Node? n = ref x!.Next; return n; }
        public Node? After() { ref Node? n = ref First()!.Next; return n; }
        public Node? Nth(int i) { ref Node? n = ref Head; while (n is not null && i > 0) { n = ref n.Next; i--; } return n; }
        }
        static class Program {
        static Node? Peek(in Chain c) => c.Head;
        static Node? Front(ref Chain c) => c.Head;
        static int Take(Node? n) => n == null ? 0 : n.Value;
        static int Give(Chain c) => 0;
        static int Look(in Node n) => n.Value;
        static void Add(ref int v, int amount) { v += amount; }
        static Node? Walk(in Chain c, int i) { ref Node? n = ref c.Head; while (n != null && i > 0) { n = ref n.Next; i--; } return n; }
        static int Main() { var c = new Chain(); c.Push(2); c.Push(1); return F(c, new Chain(), true); }
        static int F(Chain c, Chain d, bool b) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static FrontendResult Compile(string body, string members = "") =>
        RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}");

    private static CompilerDiagnostic[] Errors(string body, string members = "") =>
        [.. Compile(body, members).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    [Theory]

    // The caller uses the object where its owner keeps it.
    [InlineData("c.First()!.Value = 5; return c.First()!.Value;")]
    [InlineData("c[1]!.Value++; c.Second()!.Grow(); return c.Head!.Next!.Value;")]
    [InlineData("var n = c.First(); if (n != null) { n.Value++; } return c.Head!.Value;")]
    [InlineData("Node? n = c[0]; if (n == null) { return 0; } n.Grow(); return n.Value;")]
    [InlineData("return c.Head!.Last().Value + c.Head.Self().Value;")]
    [InlineData("c.Head!.Self().Self().Value = 3; return c.Head.Following!.Value;")]
    [InlineData("var f = c.Head!.Find(2); if (f != null) { f.Value = 7; } return c.Head.Total();")]

    // A variable with a lent object moves on to the next part.
    [InlineData("int s = 0; var n = c.First(); while (n != null) { s += n.Value; n = n.Next; } return s;")]
    [InlineData("var n = c.First(); while (n != null) { n.Value *= 2; n = n.Next; } return c.Head!.Value;")]
    [InlineData("var n = c.First(); var m = n; if (m != null) { m.Value = 4; } return c.Head!.Value;")]

    // Shared loans can overlap.
    [InlineData("var a = c.First(); var x = c.Second(); return a!.Value + x!.Value + c.Head!.Value;")]
    [InlineData("return Peek(in c)!.Value + Front(ref c)!.Value;")]

    // The loans end with the last use of the lent object.
    [InlineData("var n = c.First(); n!.Value = 1; c.Push(3); return Give(c);")]
    [InlineData("var n = c.First(); int v = n!.Value; c = new Chain(); return v;")]
    [InlineData("var a = c.First(); a!.Value = 1; var x = c.Second(); x!.Value = 2; return x.Value;")]

    // A part of a lent object can be moved out and back.
    [InlineData("var n = c.First(); if (n == null) { return 0; } var next = n.Next; n.Next = next; return n.Value;")]

    // Lending on what a parameter lends.
    [InlineData("return 0;", "static Node? Third(ref Chain c) { var s = c.Second(); if (s == null) { return null; } return s.Next; }")]
    [InlineData("return 0;", "static Node? Again(Chain c, ref Chain d) => d.First();")]

    // A ref variable that writes is no walker: it borrows exclusively also where the method lends shared.
    [InlineData("var m = Mark(ref c); return m!.Value;", "static Node? Mark(ref Chain c) { ref Node? n = ref c.Head; if (n != null) { n.Value = 9; } return n; }")]

    // An indexer that walks with a ref variable lends shared or exclusive, as its caller needs.
    [InlineData("return Look(in c) + Look(in c);", "static int Look(in Chain c) { var n = c[1]; if (n == null) { return 0; } return n.Value + c[0]!.Value; }")]
    [InlineData("var x = c[0]; var y = c[1]; return x!.Value + y!.Value + c[0]!.Value;")]
    [InlineData("c[1]!.Value = 7; var a = c[0]; return a!.Value + c[1]!.Value;")]

    // A ref variable to a part of a lent object changes it.
    [InlineData("ref int v = ref c.First()!.Value; v = 7; return c.Head!.Value;")]
    [InlineData("ref Node? r = ref c.First()!.Next; r = null; return c.Head!.Value;")]
    [InlineData("ref int e = ref c.Items()[0]; e = 5; return c.Numbers[0];")]
    [InlineData("var a = c.Items(); ref int e = ref a[1]; e = 5; return c.Numbers[1];")]
    [InlineData("var n = c.First(); ref int v = ref n!.Value; v = 3; return c.Head!.Value;")]

    // So do increments of computed properties, also of structs.
    [InlineData("c.First()!.Number++; c.First()!.Number--; return c.Head!.Value;")]
    [InlineData("c.First()!.S.Prop++; c.First()!.S.X--; return c.Head!.S.X;")]
    [InlineData("var x = c.First(); x!.Number++; x.S.Prop--; return c.Head!.Value;")]

    // A ref variable that changes its object through a struct method, a setter or a ref variable is no walker.
    [InlineData("int v = c.Bump(1)!.Value; return v + c.Head!.S.X;")]
    [InlineData("int v = c.Raise(1)!.Value; return v;")]
    [InlineData("int v = c.Set(1)!.Value; return v;")]

    // A ref variable that starts at an 'in' parameter lends shared, also where the method changes its own object.
    [InlineData("var k = new Node(0, null); int a = k.At(in c, 1)!.Value; return a + k.Value;")]
    [InlineData("return Walk(in c, 1)!.Value + Walk(in c, 0)!.Value;")]

    // An increment or a compound assignment also calls the getter, which can change the object.
    [InlineData("c.First()!.Seen++; c.First()!.Seen += 2; var x = c.First(); x!.Seen--; return c.Head!.Value;")]

    // A ref variable that walks from a lent object borrows it in the way in which the version of the method lends.
    [InlineData("c.Later()!.Value = 7; c.After()!.Value = 8; return c.Head!.Next!.Value;")]
    [InlineData("var a = c.Later(); var x = c.After(); return a!.Value + x!.Value;")]

    // 'is not null' is a comparison with null, so the indexer still lends shared from its shared version.
    [InlineData("var a = c.Nth(0); var x = c.Nth(1); return a!.Value + x!.Value;")]

    // Passing a part by ref changes the lent object.
    [InlineData("Add(ref c.First()!.Value, 10); var n = c.Second(); Add(ref n!.Value, 20); return c.Head!.Value;")]
    public void Accepts(string body, string members = "")
    {
        Assert.Empty(Errors(body, members));
        Assert.NotNull(Compile(body, members).Program);
    }

    [Theory]

    // The lent object keeps the loan of its owner.
    [InlineData("var n = c.First(); c.Push(3); n!.Value = 1; return 0;", "SS202 c.Push")]
    [InlineData("var n = c.First(); c.Push(3); return n!.Value;", "SS202 c.Push")]
    [InlineData("var n = c.First(); c.Head!.Value = 3; return n!.Value;", "SS208 c.Head")]
    [InlineData("var n = c.First(); var e = c; return n!.Value;", "SS201 c; return")]
    [InlineData("var n = c.First(); c.Head = null; return n!.Value;", "SS208 c.Head")]
    [InlineData("var a = c.First(); var x = c.First(); a!.Value = 1; x!.Value = 2; return 0;", "SS202 c.First(); a")]
    [InlineData("var n = Front(ref c); c = d; return n!.Value;", "SS208 c = d")]

    // A lent object cannot be given away.
    [InlineData("var n = c.First(); return Take(n);", "SS210 n);")]
    [InlineData("return Take(c.First());", "SS210 c.First()")]
    [InlineData("var n = c.First(); d.Head = n; return 0;", "SS210 n;")]
    [InlineData("Node? n = c.First(); Node? m = null; m = n; return 0;", "SS210 n; return")]

    // A variable with a lent object can only move on to a part of it.
    [InlineData("var n = c.First(); n = new Node(1, null); return 0;", "SS210 new Node")]
    [InlineData("var n = c.First(); n = d.First(); return 0;", "SS210 d.First()")]
    [InlineData("var n = c.First(); Replace(ref n); return 0;", "SS210 n); return")]

    // Only shared access to the owner.
    [InlineData("Peek(in c)!.Value = 1; return 0;", "SS209 Peek(in c)")]

    // The indexer lends exclusively here, so it borrows the list exclusively.
    [InlineData("var x = c[0]; var y = c[1]; x!.Value = 1; return y!.Value;", "SS202 c[1]")]

    // A ref variable from an 'in' parameter only lends shared.
    [InlineData("Walk(in c, 0)!.Value = 5; return 0;", "SS209 Walk(in c, 0)")]

    // A conditional expression that lends.
    [InlineData("var n = b ? c.First() : null; return n == null ? 0 : n.Value;", "SS100 b ? c.First() : null")]
    [InlineData("var n = c.First(); n = b ? n!.Next : null; return 0;", "SS100 b ? n!.Next : null")]
    [InlineData("var n = c.First(); n = (b ? n : n)!.Next; return 0;", "SS100 b ? n : n")]

    // The walker of the exclusive version borrows exclusively.
    [InlineData("var a = c.Later(); var x = c.Later(); a!.Value = 1; return x!.Value;", "SS202 c.Later(); a")]
    public void Rejects(string body, params string[] expected) =>
        Assert.Equal(expected, Locations(body, "static void Replace(ref Node? n) { n = null; }", expected));

    [Theory]

    // A method lends on one path and gives on another.
    [InlineData("static Node? Bad(ref Chain c, Node? x) { if (x != null) { return x; } return c.Head; }", "SS210 x;")]

    // The lent object belongs to the method.
    [InlineData("static Node? Bad() { var c = new Chain(); return c.First(); }", "SS203 c.First()")]
    [InlineData("static Node? Bad(scoped ref Chain c) => c.Head;", "SS203 c.Head")]
    [InlineData("static Node? Bad(Chain c) { var n = c.First(); return n; }", "SS203 n;")]

    // The indexer lends exclusively, but the method only has shared access to the list.
    [InlineData("static int Set(in Chain c) { c[0]!.Value = 1; return 0; }", "SS209 c[0]")]

    // A result type without '?' does not include null, also if the method lends.
    [InlineData("static Node Get(ref Chain c, bool b) { if (b) { return c.Head!; } return null!; }", "SS212 null!")]
    public void Rejects_methods(string members, params string[] expected) =>
        Assert.Equal(expected, Locations("return 0;", members, expected));

    [Theory]
    [InlineData(
        "var n = c.First(); return Take(n);",
        "'n' cannot be given away, because its object is only lent to this method; use it here, or pass it on with 'in'")]
    [InlineData(
        "var n = c.First(); n = new Node(1, null); return 0;",
        "'n' refers to a lent object, so it can only move on to a part of that object")]
    [InlineData(
        "Peek(in c)!.Value = 1; return 0;",
        "'Peek(in c)' cannot be changed here, because 'Program.Peek(in Chain)' only has shared access to what it lends")]
    [InlineData(
        "Walk(in c, 0)!.Value = 5; return 0;",
        "'Walk(in c, 0)' cannot be changed here, because 'Program.Walk(in Chain, int)' only has shared access to what it lends")]
    [InlineData(
        "var n = b ? c.First() : null; return 0;",
        "not supported: a conditional expression that lends an object")]
    [InlineData(
        "var y = c.First()!.Next; return 0;",
        "a part of a lent object is moved here, so it must be assigned again through the same lent object, on every path; store that object in a variable first; to only read the object, let the variable refer to it: 'ref readonly Node? y = ref c.First()!.Next;'")]
    [InlineData(
        "var y = c[0]!.Next; return 0;",
        "a part of a lent object is moved here, so it must be assigned again through the same lent object, on every path; store that object in a variable first; to only read the object, let the variable refer to it: 'ref readonly Node? y = ref c[0]!.Next;'")]
    public void Explains_errors(string body, string expected) =>
        Assert.Equal(expected, Assert.Single(Errors(body)).Message);

    [Fact]
    public void Explains_a_method_that_gives_and_lends() => Assert.Equal(
        "'Bad' gives an object away here, but lends one on another path; a method has to do one of them",
        Assert.Single(Errors("return 0;", "static Node? Bad(ref Chain c, Node? x) { if (x != null) { return x; } return c.Head; }")).Message);

    [Theory]
    [InlineData("static Node? Bad() { var c = new Chain(); return c.First(); }", "this object cannot be lent to the caller, because 'c' belongs to the method and ends with it")]
    [InlineData("static Node? Bad(scoped ref Chain c) => c.Head;", "'c.Head' cannot be lent to the caller, because the caller lends 'c' only for the call: the parameter is scoped")]
    public void Explains_an_object_that_cannot_be_lent(string members, string expected) =>
        Assert.Equal(expected, Assert.Single(Errors("return 0;", members)).Message);

    /// <summary>A method has a reference to its object, not to the place where the owner keeps it, see ADR-0025.</summary>
    [Fact]
    public void Explains_a_method_that_gives_its_object_away()
    {
        var error = Assert.Single(RoslynFrontend.Compile("p.cs", """
            sealed class Node { public int Value = 1; public int Give() => Program.Take(this); }
            static class Program { public static int Take(Node n) => n.Value; static int Main() => new Node().Give(); }
            """).Diagnostics);
        Assert.Equal("SS210 'this' cannot be given away, because a method only borrows its object, which stays with its owner; use it here", $"{error.Code} {error.Message}");
    }

    [Fact]
    public void Lowers_a_method_that_changes_its_object_only_for_exclusive_lending()
    {
        var program = Compile("c.Touch()!.Value = 1; return c.Touch()!.Value;").Program;
        Assert.NotNull(program);
        Assert.Equal(["Chain.Touch()"], program.Program.Methods.Select(m => m.Name).Where(n => n.Contains("Touch", StringComparison.Ordinal)));
    }

    [Fact]
    public void Lowers_each_way_of_lending_once()
    {
        var program = Compile("c.First()!.Value = 1; return c.First()!.Value;").Program;
        Assert.NotNull(program);
        var names = program.Program.Methods.Select(m => m.Name).Where(n => n.Contains("First", StringComparison.Ordinal)).Order().ToArray();
        Assert.Equal(["Chain.First() lending exclusively", "Chain.First() lending shared"], names);
    }

    /// <summary>The location of each diagnostic, as the start of the code at it or the message for other lines.</summary>
    private static IEnumerable<string> Locations(string body, string members, string[] expected) => Errors(body, members).Select((d, i) =>
    {
        string line = d.Span!.StartLine == FirstLine ? body : d.Span.StartLine == FirstLine + 2 ? members : "";
        string text = line.Length > 0 ? line[(d.Span.StartColumn - 1)..] : d.Message;
        string wanted = i < expected.Length && expected[i].Contains(' ', StringComparison.Ordinal) ? expected[i][(expected[i].IndexOf(' ', StringComparison.Ordinal) + 1)..] : "";
        return wanted.Length == 0 ? d.Code : $"{d.Code} {(text.StartsWith(wanted, StringComparison.Ordinal) ? wanted : text)}";
    });
}
