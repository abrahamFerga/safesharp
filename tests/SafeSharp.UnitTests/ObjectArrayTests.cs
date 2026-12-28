using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Arrays whose elements are objects, see ADR-0026.</summary>
public class ObjectArrayTests
{
    private const string Prelude = """
        sealed class Item { public int Value; public Item? Next; public int[] Kids = new int[3]; private int _reads; public Item(int value) { Value = value; } public void Grow() { Value++; } public void Add(int x) { Value += x; } public int Peek() { _ = Next; return 1; } public int Prop { get { _reads++; return Value; } set { Value = value; } } }
        sealed class Shelf { private Item?[] _items = new Item?[] { new Item(1) }; public Item? At(int i) => _items[i]; }
        static class Program {
        static Item? Take(ref Item? slot) { var taken = slot; slot = null; return taken; }
        static int Use(Item? item) => item == null ? 0 : item.Value;
        static int Renew(ref Item? slot) { slot = new Item(5); return 1; }
        static int Clear(ref Item?[] a) { a = new Item?[1]; return 1; }
        static int Shrink(ref int[] kids) { kids = new int[1]; return 0; }
        static ref readonly Item?[] View(ref Item?[] a) => ref a;
        static ref readonly Item?[] Pass(in Item?[] a) => ref a;
        static ref Item? Slot(ref Item? x) => ref x;
        static Item? Front(ref Item?[] a) => a[0];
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
    [InlineData("Front(ref a)!.Value = 3; return a[0]!.Value;")]
    [InlineData("foreach (var w in Items(ref a)) { w!.Value++; } return a[0]!.Value;", "static Item?[] Items(ref Item?[] a) => a;")]

    // Generic methods keep the '?' of the elements.
    [InlineData("return Count(a, 1) + Count(new Item?[] { new Item(2) }, 3L);", "static int Count<T>(Item?[] b, T x) where T : unmanaged { var c = b; var p = c[0]; return p == null ? 0 : p.Value + c.Length; }")]
    [InlineData("int s = 0; foreach (var w in Look(in a)) { s += w!.Value; } return s;", "static Item?[] Look(in Item?[] a) => a;")]

    // A later operand may replace an element of another array, or change what is in the same element.
    [InlineData("var b = new Item?[1]; a[0]!.Value = Renew(ref b[0]); return a[0]!.Value;")]
    [InlineData("var t = Take(ref a[1]); a[0]!.Next = t; return a[0]!.Next!.Value;")]

    // Reading through a 'ref readonly' result.
    [InlineData("int s = 0; foreach (var w in View(ref a)) { s += w!.Value; } return s + View(ref a)[0]!.Value;")]

    // A discard or an expression statement only reads the object, which stays where it is.
    [InlineData("_ = a[0]; _ = a[i]!.Next; _ = a[1]!.Kids; return a[0]!.Value;")]
    [InlineData("var x = new Item(3); _ = x; _ = x.Next; return x.Value;")]
    [InlineData("var p = a[0]; _ = p; return p!.Value;")]
    [InlineData("Front(ref a); _ = Front(ref a); View(ref a); return a[0]!.Value;")]
    [InlineData("var s = new Shelf(); s.At(0); _ = s.At(0); return s.At(0)!.Value;")]

    // So does a discard in a method, and in a branch of a conditional expression.
    [InlineData("var x = new Item(1); x.Next = new Item(2); return G(in x) + H(in x);", "static int G(in Item x) => x.Peek(); static int H(in Item x) { _ = x.Next; return 1; }")]
    [InlineData("var x = new Item(1); x.Next = new Item(2); x.Next!.Value += x.Peek(); return x.Next.Value;")]
    [InlineData("var s = new Shelf(); return G(in s);", "static int G(in Shelf s) { _ = s.At(0)!.Next; return 1; }")]
    [InlineData("_ = i == 0 ? a[0] : a[1]; return a[0]!.Value;")]
    [InlineData("var x = new Item(1); var y = new Item(2); _ = i == 0 ? x : i == 1 ? y : null; return x.Value + y.Value;")]

    // A getter that changes its object, while a later operand replaces another owner.
    [InlineData("Item? y = new Item(2); var x = new Item(1); x.Prop += Renew(ref y); return x.Value;")]
    [InlineData("Item? y = new Item(2); a[0]!.Prop += Renew(ref y); return a[0]!.Value;")]
    [InlineData("Item? y = new Item(2); var s = new Shelf(); s.At(0)!.Prop += Renew(ref y); return s.At(0)!.Value;")]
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
    [InlineData("System.Array.Reverse(a); return 0;", "SS100 System.Array.Reverse(a)")]
    [InlineData("System.Array.Resize(ref a, 3); return 0;", "SS206 System.Array.Resize(ref a, 3)")]

    // A loop that changes objects needs exclusive access to the array.
    [InlineData("return G(in a);", "SS209 b)", "static int G(in Item?[] b) { foreach (var w in b) { w!.Value = 1; } return 0; }")]
    [InlineData("foreach (var w in Look(in a)) { w!.Value++; } return 0;", "SS209 Look(in a)", "static Item?[] Look(in Item?[] a) => a;")]

    // So does a 'ref readonly' result, as 'in' does (ADR-0009), also in a loop.
    [InlineData("foreach (var w in View(ref a)) { w!.Value++; } return 0;", "SS209 View(ref a)")]
    [InlineData("View(ref a)[0]!.Value++; return 0;", "SS209 View(ref a)[0]!.Value")]
    [InlineData("View(ref a)[0]!.Grow(); return 0;", "SS209 View(ref a)[0]")]
    [InlineData("View(ref a)[0] = null; return 0;", "SS209 View(ref a)[0]")]
    [InlineData("foreach (var w in View(ref a)) { foreach (var v in w!.Kids) { } w.Value++; } return 0;", "SS209 View(ref a)")]

    // C# loads the object in an element, or an array in it, before it evaluates the rest of the statement. Nothing there
    // may replace that element, whatever the index, as for every loan of an element (ADR-0007).
    [InlineData("a[0]!.Value += Renew(ref a[0]); return 0;", "SS202 a[0]); return")]
    [InlineData("a[i]!.Value = Renew(ref a[i]); return 0;", "SS202 a[i]); return")]
    [InlineData("a[0]!.Value = Use(Take(ref a[0])); return 0;", "SS202 a[0])); return")]
    [InlineData("a[0]!.Add(Renew(ref a[0])); return 0;", "SS202 a[0])); return")]
    [InlineData("a[0]!.Kids[2] = Shrink(ref a[0]!.Kids); return 0;", "SS202 a[0]!.Kids); return")]
    [InlineData("return a[0]!.Kids[Shrink(ref a[0]!.Kids)];", "SS202 a[0]!.Kids)]")]
    [InlineData("a[0]!.Next = Take(ref a[1]); return 0;", "SS202 a[1]); return")]
    [InlineData("a[0]!.Kids[1] = Shrink(ref a[1]!.Kids); return 0;", "SS202 a[1]!.Kids); return")]

    // Also after a getter that changes its object: the getter cannot replace it, but the operand can.
    [InlineData("Item? x = new Item(1); x!.Prop += Renew(ref x); return 0;", "SS202 x); return")]
    [InlineData("a[0]!.Prop += Renew(ref a[0]); return 0;", "SS202 a[0]); return")]
    [InlineData("a[0]!.Prop += Clear(ref a); return 0;", "SS202 a); return")]

    // A new array has null in every element.
    [InlineData("var b = new Item[2]; return 0;", "SS212 new Item[2]")]
    [InlineData("return Pick(a, 0)!.Value;", "SS210 a[i]", "static Item? Pick(Item?[] a, int i) => a[i];")]
    public void Rejects(string body, string expected, string members = "") =>
        Assert.Equal(expected, Assert.Single(Locations(body, members, expected)));

    [Theory]
    [InlineData(
        "return Use(a[0]);",
        "'a[0]' cannot be moved out of its array; take it out with a method that has a 'ref' parameter and puts null in its place; if 'Use' only reads it, let it take it with 'in'")]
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
        "the elements of a new array are null, so the element type of an array of objects or arrays needs '?', as in 'Item?[]'")]
    [InlineData(
        "foreach (var w in View(ref a)) { w!.Value++; } return 0;",
        "'View(ref a)' cannot be changed through the variable of the loop here, because 'View(ref a)' returns a shared reference; use 'ref' instead of 'ref readonly'")]
    [InlineData(
        "View(ref a)[0]!.Value++; return 0;",
        "'View(ref a)[0]!.Value' cannot be changed here, because 'View(ref a)' returns a shared reference; use 'ref' instead of 'ref readonly'")]

    // C# loads an object before the operand that would replace it.
    [InlineData(
        "a[0]!.Next = Take(ref a[1]); return 0;",
        "'a[...]' cannot be borrowed exclusively; C# has already loaded 'a[...]' at line {line}, column 1, so it must stay in its place until the assignment, call or index that needs it; the compiler does not tell elements apart by their indexes")]
    [InlineData(
        "var x = new Item(1); x.Kids[0] = Shrink(ref x.Kids); return 0;",
        "'x.Kids' cannot be borrowed exclusively; C# has already loaded 'x.Kids' at line {line}, column 22, so it must stay in its place until the assignment, call or index that needs it")]

    // The indexes are only named where they can differ.
    [InlineData(
        "a[0]!.Value += Renew(ref a[0]); return 0;",
        "'a[...]' cannot be borrowed exclusively; C# has already loaded 'a[...]' at line {line}, column 1, so it must stay in its place until the assignment, call or index that needs it")]
    [InlineData(
        "a[i]!.Value += Renew(ref a[i]); return 0;",
        "'a[...]' cannot be borrowed exclusively; C# has already loaded 'a[...]' at line {line}, column 1, so it must stay in its place until the assignment, call or index that needs it")]
    [InlineData(
        "a[0]!.Value += Clear(ref a); return 0;",
        "'a' cannot be borrowed exclusively; C# has already loaded 'a[...]' at line {line}, column 1, so it must stay in its place until the assignment, call or index that needs it")]
    [InlineData(
        "a[i]!.Next!.Value += Renew(ref a[i]!.Next); return 0;",
        "'a[...].Next' cannot be borrowed exclusively; C# has already loaded 'a[...].Next' at line {line}, column 1, so it must stay in its place until the assignment, call or index that needs it")]

    // A 'ref readonly' result of a method with 'in' needs both changed.
    [InlineData(
        "foreach (var w in Pass(in a)) { w!.Value++; } return 0;",
        "'Pass(in a)' cannot be changed through the variable of the loop here, because 'Pass(in a)' returns a shared reference; use 'ref' instead of 'ref readonly', and instead of 'in' for its parameters")]

    // A comparison with null proves nothing about an element, and C# does not check for null when it takes a reference.
    [InlineData(
        "return a[0].Value;",
        "'a[...]' can be null here, and a comparison with null proves nothing about an element; let the program fail in that case with 'a[...]!', which only works before a member or an index and in foreach")]
    [InlineData(
        "ref Item r = ref a[0]!; return r.Value;",
        "'a[...]' can be null here, and C# does not check for null when it takes a reference, also not with '!'; give the reference a type with '?'")]
    [InlineData(
        "var x = new Item(1); ref Item r = ref x.Next!; return r.Value;",
        "'x.Next' can be null here, and C# does not check for null when it takes a reference, also not with '!'; compare it with null before, or give the reference a type with '?'")]

    // Nor can a comparison prove anything about a result, because each call gives a new one.
    [InlineData(
        "Item? y = new Item(1); if (Slot(ref y) != null) { ref Item r = ref Slot(ref y)!; r.Value++; } return 0;",
        "this value can be null here, and C# does not check for null when it takes a reference, also not with '!'; give the reference a type with '?'")]
    [InlineData(
        "return Front(ref a).Value;",
        "this value can be null here; let the program fail in that case with '!', which only works before a member or an index and in foreach")]
    public void Explains_errors(string body, string expected) =>
        Assert.Equal(expected.Replace("{line}", $"{FirstLine}", StringComparison.Ordinal), Assert.Single(Errors(body)).Message);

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
