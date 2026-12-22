using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Arrays whose elements are objects, see ADR-0018.</summary>
public class ObjectArrayTests
{
    private const string Prelude = """
        sealed class Item { public int Value; public Item? Next; public Item(int value) { Value = value; } public void Grow() { Value++; } }
        static class Program {
        static Item? Take(ref Item? slot) { var taken = slot; slot = null; return taken; }
        static int Use(Item? item) => item == null ? 0 : item.Value;
        static int Main() { return F(new Item?[] { new Item(1), new Item(2) }, 0); }
        static int F(Item?[] a, int i) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static FrontendResult Compile(string body, string members = "") =>
        RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}");

    private static CompilerDiagnostic[] Errors(string body, string members = "") =>
        [.. Compile(body, members).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    [Theory]

    // Elements in place.
    [InlineData("a[i]!.Value = 5; return a[i]!.Value;")]
    [InlineData("a[0]!.Grow(); a[1]!.Value += a[0]!.Value; return a[1]!.Value;")]
    [InlineData("if (a[0] == null || a[1] is null) { return 0; } return 1;")]

    // Variables that borrow an element or a part of it.
    [InlineData("var p = a[i]; if (p != null) { p.Value++; } return a[i]!.Value;")]
    [InlineData("var x = a[0]; var y = a[1]; return x!.Value + y!.Value;")]
    [InlineData("var n = a[0]!.Next; return n == null ? 1 : 0;")]
    [InlineData("var p = a[0]; while (p != null) { p = p.Next; } return 0;")]

    // Assigning, creating and taking.
    [InlineData("a[i] = new Item(7); a[1] = null; return a[i]!.Value;")]
    [InlineData("var t = Take(ref a[0]); a[1] = t; return a[1]!.Value;")]
    [InlineData("a[1] = new Item(3) { Next = Take(ref a[1]) }; return a[1]!.Next!.Value;")]
    [InlineData("var b = new Item?[] { new Item(3), null }; return b.Length;")]
    [InlineData("Item?[] b = { Take(ref a[0]) }; return b[0]!.Value;")]
    [InlineData("var b = new Item?[3]; b[2] = Take(ref a[1]); return Use(Take(ref b[2]));")]

    // Loops.
    [InlineData("int s = 0; foreach (var p in a) { if (p != null) { s += p.Value; } } return s;")]
    [InlineData("foreach (var p in a) { p!.Value++; } return a[0]!.Value;")]

    // Methods that lend an element.
    [InlineData("return Pick(in a, 1)!.Value;", "static Item? Pick(in Item?[] a, int i) => a[i];")]
    [InlineData("Front(ref a)!.Value = 3; return a[0]!.Value;", "static Item? Front(ref Item?[] a) => a[0];")]
    [InlineData("foreach (var w in Items(ref a)) { w!.Value++; } return a[0]!.Value;", "static Item?[] Items(ref Item?[] a) => a;")]

    // Generic methods keep the '?' of the elements.
    [InlineData("return Count(a, 1) + Count(new Item?[] { new Item(2) }, 3L);", "static int Count<T>(Item?[] b, T x) where T : unmanaged { var c = b; var p = c[0]; return p == null ? 0 : p.Value + c.Length; }")]
    [InlineData("int s = 0; foreach (var w in View(in a)) { s += w!.Value; } return s;", "static Item?[] View(in Item?[] a) => a;")]
    public void Accepts(string body, string members = "")
    {
        Assert.Empty(Errors(body, members));
        Assert.NotNull(Compile(body, members).Program);
    }

    [Theory]

    // An element cannot leave its array, and nor can a part of the object in it.
    [InlineData("return Use(a[0]);", "SS210 a[0]")]
    [InlineData("a[1] = a[0]; return 0;", "SS210 a[0]")]
    [InlineData("return Use(a[0]!.Next);", "SS210 a[0]!.Next")]
    [InlineData("var b = new Item?[] { a[0] }; return 0;", "SS210 a[0]")]

    // A variable with an element borrows the array.
    [InlineData("var x = a[0]; a[1] = new Item(3); return x!.Value;", "SS208 a[1]")]
    [InlineData("var x = a[0]; var y = a[1]; x!.Value = 5; y!.Value = 6; return x.Value;", "SS202 a[1]")]
    [InlineData("var x = a[0]; var b = a; return x!.Value;", "SS201 a; return")]
    [InlineData("var x = a[0]; x = new Item(1); return 0;", "SS210 new Item(1)")]
    [InlineData("foreach (var p in a) { a[0] = null; } return 0;", "SS208 a[0]")]

    // Library methods that would copy or move elements are not supported for objects.
    [InlineData("System.Array.Reverse(a); return 0;", "SS206 System.Array.Reverse(a)")]
    [InlineData("System.Array.Resize(ref a, 3); return 0;", "SS206 System.Array.Resize(ref a, 3)")]

    // A loop that changes objects needs exclusive access to the array.
    [InlineData("return G(in a);", "SS209 b)", "static int G(in Item?[] b) { foreach (var w in b) { w!.Value = 1; } return 0; }")]
    [InlineData("foreach (var w in View(in a)) { w!.Value++; } return 0;", "SS209 View(in a)", "static Item?[] View(in Item?[] a) => a;")]

    // A new array has null in every element.
    [InlineData("var b = new Item[2]; return 0;", "SS212 new Item[2]")]
    [InlineData("return Pick(a, 0)!.Value;", "SS210 a[i]", "static Item? Pick(Item?[] a, int i) => a[i];")]
    public void Rejects(string body, string expected, string members = "") =>
        Assert.Equal(expected, Assert.Single(Locations(body, members, expected)));

    [Theory]
    [InlineData(
        "return Use(a[0]);",
        "'a[0]' cannot be moved out of its array; take it out with a method that has a 'ref' parameter and puts null in its place")]
    [InlineData(
        "var p = a[0]; return Use(p);",
        "'p' cannot be given away, because it borrows an object that stays in its array; use it here, or take the object out with a method that has a 'ref' parameter and puts null in its place")]
    [InlineData(
        "foreach (var p in a) { Use(p); } return 0;",
        "'p' cannot be given away, because it borrows an object that stays in its array; use it here, or take the object out with a method that has a 'ref' parameter and puts null in its place")]
    [InlineData(
        "ref Item? r = ref a[0]; var x = r; return 0;",
        "'r' is moved here, so it must be assigned again while 'r' refers to it, on every path")]
    [InlineData(
        "var b = new Item[2]; return 0;",
        "the elements of a new array are null, so the element type of an array of objects needs '?', as in 'Item?[]'")]
    public void Explains_errors(string body, string expected) =>
        Assert.Equal(expected, Assert.Single(Errors(body)).Message);

    [Fact]
    public void Gives_an_array_of_objects_its_type_in_MIR()
    {
        var program = Compile("var b = new Item?[2]; b[0] = new Item(1); return 0;").Program!;
        Assert.Contains(
            program.Program.Methods.SelectMany(m => m.Locals),
            l => l.Type is { Kind: MirTypeKind.Array, Element: { Kind: MirTypeKind.Nullable, Element.Kind: MirTypeKind.Owner } });
    }

    /// <summary>The location of each error, as its code and the start of the code at it.</summary>
    private static IEnumerable<string> Locations(string body, string members, string expected) => Errors(body, members).Select(d =>
    {
        string line = d.Span!.StartLine == FirstLine ? body : d.Span.StartLine == FirstLine + 2 ? members : "";
        string text = line.Length > 0 ? line[(d.Span.StartColumn - 1)..] : d.Message;
        string wanted = expected[(expected.IndexOf(' ', StringComparison.Ordinal) + 1)..];
        return $"{d.Code} {(text.StartsWith(wanted, StringComparison.Ordinal) ? wanted : text)}";
    });
}
