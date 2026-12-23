using Microsoft.CodeAnalysis;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Collections of objects, arrays and other collections, and <c>out</c> for objects, see ADR-0021.</summary>
public class ObjectCollectionTests
{
    private const string Prelude = """
        using System.Collections.Generic;
        sealed class Item { public int V; public Item(int v) { V = v; } }
        sealed class Node { public int V; public List<Node> Kids = new List<Node>(); public Item Item = new Item(1); }
        static class Program {
        static int ClearInts(ref List<int> a) { a.Clear(); return 1; }
        static int ReplaceInts(ref List<int> a) { a = new List<int>(); return 1; }
        static int ClearItems(ref List<Item> a) { a.Clear(); return 1; }
        static int ReplaceItems(ref List<Item> a) { a = new List<Item>(); return 1; }
        static int ClearNodes(ref List<Node> a) { a.Clear(); return 1; }
        static int ClearRows(ref List<List<int>> a) { a.Clear(); return 1; }
        static int AddRow(ref List<List<int>> a) { a.Add(new List<int>()); return 1; }
        static int ClearRow(ref List<List<int>> a) { a[0].Clear(); return 1; }
        static bool TryGet(int i, out Item? item) { if (i > 0) { item = new Item(i); return true; } item = null; return false; }
        static int Consume(Item x) => x.V;
        static int Main() { return F(new Item(1), 1); }
        static int F(Item a, int i) {
        var list = new List<Item> { new Item(3) }; var maybe = new List<Item?> { null }; var stack = new Stack<Item>(); var queue = new Queue<Item>();
        var map = new Dictionary<int, Item>(); var ints = new List<int> { 1 }; var nodes = new List<Node> { new Node() };
        var rows = new List<List<int>> { new List<int> { 1 } }; var arrays = new List<int[]> { new int[2] };

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static CompilerDiagnostic[] Errors(string body, string members = "") =>
        [.. RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}}\n{members}\n}}\n").Diagnostics.Where(d => d.Severity == Severity)];

    private const IR.DiagnosticSeverity Severity = IR.DiagnosticSeverity.Error;

    [Theory]
    // An argument can change the collection of its own call, because C# only loads the collection. What it holds then
    // must not be gone.
    [InlineData("ints.Add(ClearInts(ref ints)); ints[0] = ClearInts(ref ints); ints.Insert(0, ClearInts(ref ints)); return 0;", null)]
    [InlineData("list.Add(new Item(ClearItems(ref list))); list[0] = new Item(ClearItems(ref list)); return 0;", null)]
    [InlineData("queue.Enqueue(queue.Dequeue()); stack.Push(stack.Pop()); return 0;", null)]
    [InlineData("nodes[0].Item.V = ClearItems(ref list); return 0;", null)] // Another variable.
    [InlineData("rows.Add(new List<int> { AddRow(ref rows) }); return 0;", null)]
    [InlineData("rows[0].Add(ClearInts(ref ints)); return 0;", null)]
    [InlineData("ints[0] = ReplaceInts(ref ints); return 0;", "SS202")]
    [InlineData("ints.Add(ReplaceInts(ref ints)); return 0;", "SS202")]
    [InlineData("list[0] = new Item(ReplaceItems(ref list)); return 0;", "SS202")]
    [InlineData("list[0].V = ClearItems(ref list); return 0;", "SS202")]
    [InlineData("nodes[0].V = ClearNodes(ref nodes); return 0;", "SS202")]
    [InlineData("nodes[0].Kids.Add(Make(ref nodes)); return 0;", "SS202", "static Node Make(ref List<Node> a) { a.Clear(); return new Node(); }")]
    [InlineData("var node = new Node(); node.Kids[0].Kids.Add(Make(ref node)); return 0;", "SS202", "static Node Make(ref Node a) { a.Kids.Clear(); return new Node(); }")]
    [InlineData("rows[0].Add(ClearRows(ref rows)); return 0;", "SS202")]
    [InlineData("rows[0].Add(AddRow(ref rows)); return 0;", "SS202")]
    [InlineData("rows[0].Add(ClearRow(ref rows)); return 0;", "SS202")]
    [InlineData("arrays[0][Fill(ref arrays)] = 1; return 0;", "SS202", "static int Fill(ref List<int[]> a) { a.Add(new int[1]); return 0; }")]
    public void An_argument_can_only_change_what_the_statement_does_not_hold(string body, string? code, string members = "")
    {
        var errors = Errors(body, members);

        if (code is null)
        {
            Assert.Empty(errors);
        }
        else
        {
            Assert.StartsWith(code, Assert.Single(errors.DistinctBy(e => e.Span)).Code, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// What a method replaces is known by type. A type parameter means what the call gives it, and stands for anything in
    /// generic code.
    /// </summary>
    [Theory]
    [InlineData("h.Ints.Add(Clear(ref h.Items)); return 0;", null)]
    [InlineData("h.Ints.Add(ClearItems(ref h)); return 0;", null, "static int ClearItems(ref Hall a) { a.Items.Clear(); return 1; }")]
    [InlineData("h.Ints.Add(NewItems(ref h)); return 0;", null, "static int NewItems(ref Hall a) { a.Items = new List<Item>(); return 1; }")]
    [InlineData("h.Ints.Add(ClearInts(ref h)); return 0;", null, "static int ClearInts(ref Hall a) { a.Ints.Clear(); return 1; }")]
    [InlineData("h.Ints.Add(NewInts(ref h)); return 0;", "SS202", "static int NewInts(ref Hall a) { a.Ints = new List<int>(); return 1; }")]
    [InlineData("h.Ints.Add(Outer(ref h)); return 0;", "SS202", "static int Outer(ref Hall a) => 1 + Inner(ref a); static int Inner(ref Hall a) { a.Ints = new List<int>(); return 1; }")]
    [InlineData("h.Item.V = ClearItems(ref h); return 0;", "SS202", "static int ClearItems(ref Hall a) { a.Items.Clear(); return 1; }")]
    [InlineData("h.Item.V = ClearNodes(ref h); return 0;", "SS202", "static int ClearNodes(ref Hall a) { a.Nodes.Clear(); return 1; }")] // A node has an item.
    [InlineData("h.Node.V = ClearItems(ref h); return 0;", null, "static int ClearItems(ref Hall a) { a.Items.Clear(); return 1; }")]
    [InlineData("h.Node.V = Sort(ref h); return 0;", null, "static int Sort(ref Hall a) { a.Ints.Sort(); a.Ints.RemoveAt(0); return 1; }")]
    [InlineData("h.Node.V = Reset(ref h.Items); return 0;", null)]
    [InlineData("h.Node.V = Both(ref h); return 0;", null, "static int Both(ref Hall a) => Reset(ref a.Items) + Reset(ref a.Ints);")]
    [InlineData("h.Node.V = Both(ref h); return 0;", "SS202", "static int Both(ref Hall a) => Reset(ref a.Items) + Reset(ref a.Nodes);")]
    [InlineData("return 0;", "SS202", "static void G<T>(ref Rack<T> r, T x) { r.Item.V = Drop(ref r, x); } static int Drop<T>(ref Rack<T> r, T x) { r.Rest.Add(x); r.Rest.RemoveAt(0); return 1; }")]
    [InlineData("return 0;", null, "static void G<T>(ref Rack<T> r) where T : unmanaged { r.Item.V = Drop(ref r); } static int Drop<T>(ref Rack<T> r) where T : unmanaged { r.Rest.Clear(); return 1; }")]
    public void What_an_argument_replaces_is_known_by_type(string body, string? code, string members = "")
    {
        const string Types = """
            static int Clear<T>(ref List<T> a) { a.Clear(); return 1; }
            static int Reset<T>(ref List<T> a) { a = new List<T>(); return 1; }
            }
            sealed class Hall { public List<int> Ints = new List<int>(); public List<Item> Items = new List<Item>(); public List<Node> Nodes = new List<Node>(); public Item Item = new Item(1); public Node Node = new Node(); }
            sealed class Rack<T> { public Item Item = new Item(1); public List<T> Rest = new List<T>(); }
            static class More {
            """;
        var errors = Errors($"var h = new Hall(); {body}", $"{members} {Types}");

        Assert.Equal(code is null ? [] : [code], errors.Select(e => e.Code));
    }

    [Theory]

    // An element that is a value is copied. An object, an array or a collection is lent.
    [InlineData("int x = ints[0]; ints.Clear(); return x;", null)]
    [InlineData("var x = list[0]; int v = x.V; list.Clear(); return v;", null)]
    [InlineData("var x = list[0]; list.Clear(); return x.V;", "SS202")]
    [InlineData("var x = rows[0]; rows.Clear(); return x.Count;", "SS202")]
    [InlineData("var x = arrays[0]; arrays.Clear(); return x[0];", "SS202")]
    [InlineData("int x = rows[0][0]; rows.Clear(); return x;", null)]
    [InlineData("ref int x = ref arrays[0][0]; arrays.Clear(); return x;", "SS202")]
    [InlineData("var x = list[0]; var y = list[0]; return x.V + y.V;", null)]
    [InlineData("var x = list[0]; var y = list[0]; x.V++; return y.V;", "SS202")]
    [InlineData("foreach (var x in ints) { i += x; } ints.Clear(); return i;", null)]
    [InlineData("foreach (var x in list) { x.V++; } foreach (var x in list) { i += x.V + list.Count; } return i;", null)]
    [InlineData("foreach (var x in list) { x.V += list.Count; } return i;", "SS202")]
    [InlineData("foreach (var row in rows) { row.Add(1); } foreach (var row in rows) { i += row.Count + rows.Count; } return i;", null)]
    [InlineData("foreach (var row in rows) { row.Add(rows.Count); } return i;", "SS202")]
    [InlineData("foreach (var array in arrays) { array[0]++; } foreach (var array in arrays) { i += array[0] + arrays.Count; } return i;", null)]
    [InlineData("foreach (var array in arrays) { array[0] += arrays.Count; } return i;", "SS202")]
    [InlineData("foreach (var node in nodes) { foreach (var kid in node.Kids) { kid.V++; } } return i;", null)]
    [InlineData("foreach (var node in nodes) { foreach (var kid in node.Kids) { kid.V += nodes.Count; } } return i;", "SS202")]
    [InlineData("foreach (var node in nodes) { foreach (var kid in node.Kids) { i += kid.V + nodes.Count; } } return i;", null)]
    [InlineData("foreach (var (k, x) in map) { x.V += k; } foreach (var x in map.Values) { i += x.V + map.Count; } return i;", null)]
    [InlineData("foreach (var x in map.Values) { x.V += map.Count; } return i;", "SS202")]
    public void Elements_are_copied_or_lent(string body, string? code)
    {
        var errors = Errors(body);

        Assert.Equal(code is null ? [] : [code], errors.Select(e => e.Code));
    }

    [Theory]
    [InlineData("if (stack.TryPop(out var x)) { return x.V; } return 0;", null)]
    [InlineData("if (stack.TryPop(out Item? x)) { list.Add(x); } return 0;", null)]
    [InlineData("if (!queue.TryDequeue(out var x)) { return 0; } return x.V;", null)]
    [InlineData("while (queue.TryDequeue(out var x)) { stack.Push(x); } return 0;", null)]
    [InlineData("if (map.Remove(1, out var x) && x.V > 0) { return Consume(x); } return 0;", null)]
    [InlineData("return stack.TryPop(out var x) ? x.V : 0;", null)]
    [InlineData("stack.TryPop(out _); map.Remove(1, out _); return 0;", null)]
    [InlineData("Item? x = a; stack.TryPop(out x); if (x != null) { return x.V; } return 0;", null)]
    [InlineData("Item? x; if (i > 0) { stack.TryPop(out x); } else { queue.TryDequeue(out x); } return x == null ? 0 : x.V;", null)]
    [InlineData("if (TryGet(i, out var x) && x != null) { list.Add(x); } return 0;", null)]
    [InlineData("TryGet(1, out var x); TryGet(2, out x); return x == null ? 0 : Consume(x);", null)]
    [InlineData("for (int k = 0; k < 3; k++) { TryGet(k, out var x); if (x != null) { list.Add(x); } } return list.Count;", null)]
    [InlineData("int n = 0; if (Number(out n)) { return n; } return 0;", null, "static bool Number(out int n) { n = 1; return true; }")]
    [InlineData("var row = new Stack<List<int>>(); if (row.TryPop(out var x)) { x.Add(1); rows.Add(x); } return 0;", null)]
    [InlineData("var row = new Stack<int[]>(); if (row.TryPop(out int[]? x)) { x[0]++; arrays.Add(x); } return 0;", null)]
    [InlineData("var many = new Stack<Item?>(); if (many.TryPop(out var x) && x != null) { return x.V; } return 0;", null)]

    // Only a true result of the library proves that there is an object.
    [InlineData("stack.TryPop(out var x); return x.V;", "SS212")]
    [InlineData("if (stack.TryPop(out var x)) { return 0; } return x.V;", "SS212")]
    [InlineData("if (TryGet(i, out var x)) { return x.V; } return 0;", "SS212")]
    [InlineData("var many = new Stack<Item?>(); if (many.TryPop(out var x)) { return x.V; } return 0;", "SS212")]
    [InlineData("if (stack.TryPop(out var x) || i > 0) { return Consume(x); } return 0;", "SS212")]
    [InlineData("if (stack.TryPop(out Item x)) { return x.V; } return 0;", "SS212")]
    [InlineData("stack.TryPop(out a); return 0;", "SS212")]

    // The argument is an exclusive borrow until the call ends.
    [InlineData("Item? x = a; return Both(out x, in x);", "SS202", "static int Both(out Item? y, in Item? z) { y = null; return z == null ? 0 : 1; }")]
    [InlineData("Item? x = a; return Both(in x, out x);", "SS202", "static int Both(in Item? z, out Item? y) { int n = z == null ? 0 : 1; y = null; return n; }")]
    [InlineData("Item? x = a; ref Item? r = ref x; TryGet(1, out x); return r == null ? 0 : 1;", "SS202")]
    [InlineData("var x = a; TryGet(1, out Item? y); return Consume(x) + Consume(x);", "SS200")]
    [InlineData("if (stack.TryPop(out var x)) { list.Add(x); return x.V; } return 0;", "SS200")]
    public void Out_gives_an_object_or_null(string body, string? code, string members = "")
    {
        var errors = Errors(body, members);

        Assert.Equal(code is null ? [] : [code], errors.Select(e => e.Code));
        Assert.All(errors, e => Assert.True(e.Span!.StartLine >= FirstLine, $"{e}"));
    }

    [Theory]
    [InlineData("static void G(out Item x) { x = new Item(1); }")]
    [InlineData("static void G(out int[] x) { x = new int[1]; }")]
    [InlineData("static void G<T>(out T x) where T : class { x = null!; }")]
    [InlineData("static void G(ref Item? x) { TryGet(1, out x); }")]
    [InlineData("static void G(out Item? x) { TryGet(1, out x); }")]
    [InlineData("static void G(Item?[] x) { TryGet(1, out x[0]); }")]
    public void Rejects_other_forms_of_out(string member)
    {
        var errors = Errors("return 0;", member);

        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.Contains(e.Code, new[] { DiagnosticCodes.UnsupportedFeature, DiagnosticCodes.MayBeNull }));
        Assert.Contains(errors, e => e.Code == DiagnosticCodes.UnsupportedFeature);
    }

    [Theory]
    [InlineData("rows.Add(rows[0]);", "SS210")]
    [InlineData("var all = new List<List<Item>>(); all.Add(list); return list.Count;", "SS200")]
    [InlineData("List<List<Item>> all = new List<List<Item>>(); List<List<Item?>> other = all;", "SS212")]
    [InlineData("var all = new List<List<Item>>(); var x = all[0]; G(in x);", "SS212", "static void G(in List<Item?> x) { }")]
    [InlineData("var x = new List<int[]?>(); List<int[]> y = x;", "SS212")]
    [InlineData("rows.Add(null!);", "SS212")]
    [InlineData("arrays.Add(null!);", "SS212")]
    [InlineData("var x = new int[2][];", "SS212")]
    [InlineData("var x = new List<int>[2];", "SS212")]
    [InlineData("var x = new int[]?[2]; return x[0].Length;", "SS212")]
    [InlineData("var x = new HashSet<List<int>>();", "SS100")]
    [InlineData("var x = new List<int[,]>();", "SS100")]
    [InlineData("var x = new List<List<int?>>();", "SS100")]
    [InlineData("var x = new List<IEnumerable<int>>();", "SS100")]
    [InlineData("rows.Contains(rows[0]);", "SS100")]
    public void Rejects_wrong_uses_of_collections_in_collections(string body, string code, string members = "")
    {
        var errors = Errors($"{body} return 0;", members);

        Assert.Equal(code, errors[0].Code);
        Assert.All(errors, e => Assert.Equal(errors[0].Span!.StartLine, e.Span!.StartLine));
    }

    /// <summary>C# has no way to write this in the library, so the compiler has a table. ADR-0021 lists the same members.</summary>
    [Fact]
    public void Only_these_members_need_elements_that_are_values()
    {
        var compilation = CSharpProgram.Create(CSharpProgram.Parse(Microsoft.CodeAnalysis.Text.SourceText.From("sealed class C { }"), "p.cs"));
        var item = compilation.GetTypeByMetadataName("C")!.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        var rejected = StandardLibrary.Instance.Bodies.Select(b => b.Symbol)
            .Where(m => m is { ContainingType.Name: "List" or "Stack" or "Queue" or "Dictionary" })
            .Select(m => ProgramSymbols.MemberOf(ProgramSymbols.Construct(m.ContainingType, m.ContainingType.TypeParameters.Select(p => SubsetTypes.IsValueParameter(p) ? compilation.GetSpecialType(SpecialType.System_Int32) : item)), m))
            .Where(m => StandardLibrary.RejectElements(m.ContainingType, m) is not null)
            .Select(m => $"{m.ContainingType.Name}.{m.Name}({m.Parameters.Length})");

        Assert.Equal(
            [
                "Dictionary.ItemAt(1)", "Dictionary.TryGetValue(2)", "List.Contains(1)", "List.IndexOf(1)", "List.LastIndexOf(1)", "List.Remove(1)", "List.Sort(0)", "List.ToArray(0)",
                "Queue.Contains(1)", "Queue.ToArray(0)", "Queue.TryPeek(1)", "Stack.Contains(1)", "Stack.ToArray(0)", "Stack.TryPeek(1)",
            ],
            rejected.Order(StringComparer.Ordinal));
    }

    /// <summary>.NET gives null through these parameters exactly when the result is false, which SafeSharp relies on.</summary>
    [Fact]
    public void The_out_parameters_of_dotnet_can_be_null_only_when_the_result_is_false()
    {
        var compilation = CSharpProgram.Create();
        var methods = new[] { "Stack`1", "Queue`1", "Dictionary`2" }
            .SelectMany(n => compilation.GetTypeByMetadataName($"System.Collections.Generic.{n}")!.GetMembers().OfType<IMethodSymbol>())
            .Where(m => m.DeclaredAccessibility == Accessibility.Public && !m.IsGenericMethod && m.Parameters.Any(p => p.RefKind == RefKind.Out))
            .ToArray();

        Assert.Equal(["Remove", "TryDequeue", "TryGetValue", "TryPeek", "TryPeek", "TryPop"], methods.Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.All(methods, method =>
        {
            var attribute = Assert.Single(method.Parameters.Single(p => p.RefKind == RefKind.Out).GetAttributes(), a => a.AttributeClass!.Name == "MaybeNullWhenAttribute");
            Assert.False((bool)attribute.ConstructorArguments[0].Value!);
        });
        Assert.Equal(["Remove", "TryDequeue", "TryPop"], methods.Where(StandardLibrary.GivesElementIfTrue).Select(m => m.Name).Order(StringComparer.Ordinal));
    }
}
