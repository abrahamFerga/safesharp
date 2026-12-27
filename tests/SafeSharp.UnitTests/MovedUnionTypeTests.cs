using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Which types can be a case of a union, when a union moves, and how it gets its value, see ADR-0030, section 8.</summary>
public class MovedUnionTypeTests
{
    private const string Types = """

        sealed class Node { public int N; public Node? Next; public Node(int n) { N = n; } }
        sealed class Box<T> { public T? Value; }
        struct Good { public Node? Value; public string? Name; public int Count; public Good(Node? value) { Value = value; } }
        struct Bad { public int Code; public Bad(int code) { Code = code; } }
        struct Named { public string? Name; }
        union U(Good, Bad, Node) { public int Id() => 1; public static U operator +(U a, int b) => a; }
        union Copied(Bad, int);
        union Shared(Named, int);
        """;

    private const string Rest = "zero Val<Good>, zero Val<Bad>, ";

    // Making and moving

    [Theory]
    [InlineData("U u = new Node(1);", "_3 = wrap _2", "= new U(const 3, " + Rest + "move _3)")]
    [InlineData("Node n = new Node(1); U u = n;", "= move _1", "= wrap", "= new U(const 3, " + Rest + "move")]
    [InlineData("Node n = new Node(1); U u = new U(n);", "= move _1", "= wrap", "= new U(const 3, " + Rest + "move")]
    [InlineData("Node n = new Node(1); var u = (U)n;", "= move _1", "= wrap", "= new U(const 3, " + Rest + "move")]
    [InlineData("Node? n = new Node(1); if (n != null) { U u = n; }", "= move _1", "= unwrap", "= wrap", "= new U(const 3, ")]
    [InlineData("Good g = default; U u = g;", "= move _1", "= new U(const 1, move", "zero Val<Bad>, null Own<Node>?)")]
    [InlineData("U u = new Bad(2);", "= new U(const 2, zero Val<Good>, copy", "null Own<Node>?)")]
    [InlineData("U u = new Bad(2); U v = u;", "= move _1")]
    [InlineData("U u = new Bad(2); Use(u);", "= move _1", "call Program.Use(Val<U>) [move")]
    [InlineData("Use(new Node(1));", "= wrap", "= new U(const 3, ", "call Program.Use(Val<U>) [move")]
    [InlineData("U u = new Bad(2); u = Id(u);", "= move _1", "call Program.Id(Val<U>) [move", "_1 = move")]
    [InlineData("var h = new Holder(new Bad(2)); h.F = new Node(1);", "= wrap", "replace _1.0 = move")]
    [InlineData("var h = new Holder(new Bad(2)); U u = h.F; h.F = u;", "= take _1.0", "replace _1.0 = move")]
    [InlineData("bool b = true; U u = b ? new Good(null) : new Node(1);", "= new U(const 1, move", "= new U(const 3, ")]
    public void Moves(string body, params string[] expected)
    {
        string main = LowerMain(body);
        int position = 0;
        foreach (string text in expected)
        {
            int found = main.IndexOf(text, position, StringComparison.Ordinal);
            Assert.True(found >= 0, $"'{text}' is missing in:\n{main}");
            position = found + 1;
        }

        Assert.DoesNotContain("zero Val<U>", main);
        Verify(InMain(body));
    }

    /// <summary>A case for an object can be null in MIR, because it is while the union has another case. The fields are in the order of the tags.</summary>
    [Fact]
    public void The_field_of_a_case_has_the_index_of_its_tag()
    {
        var symbols = Prepare(InMain(""), out _);

        Assert.Equal(["i32 tag", "Val<Good> case1", "Val<Bad> case2", "Own<Node>? case3"], FieldsOf(symbols, "U"));
        Assert.Equal(["i32 tag", "Val<Bad> case1", "i32 case2"], FieldsOf(symbols, "Copied"));
        Assert.Equal(["i32 tag", "Val<Named> case1", "i32 case2"], FieldsOf(symbols, "Shared"));
        Assert.Equal(["Good", "U"], Moved(symbols));
    }

    /// <summary>The frontend knows the kind before the fields, and the verifier finds it in the fields. They must agree.</summary>
    [Fact]
    public void Agrees_with_the_kinds_of_MIR()
    {
        var symbols = Prepare(InMain(""), out _);
        var kinds = new SharedValues(symbols.Classes);

        Assert.All(symbols.Classes.Where(c => c.IsStruct), c =>
        {
            var type = MirType.Struct(c.Id);
            Assert.Equal(kinds.IsMovedStruct(type), symbols.IsMovedStruct(type));
            Assert.Equal(kinds.IsShared(type), symbols.IsShared(type));
        });
    }

    [Theory]
    [InlineData("Copied c = 1; Copied d = c; Copied e = c;", "= copy _1")]
    [InlineData("Shared c = 1; Shared d = c; Shared e = c;", "= share _1")]
    public void Unions_without_objects_do_not_move(string body, string expected)
    {
        string main = LowerMain(body);

        Assert.Equal(3, main.Split(expected).Length);
        Assert.DoesNotContain("move _1", main);
    }

    [Theory]
    [InlineData("Node n = new Node(1); U u = n; n.N = 2;", "SS200", "'n' no longer owns an object")]
    [InlineData("Good g = default; U u = g; g.Count = 2;", "SS200", "'g'")]
    [InlineData("U u = new Bad(1); U v = u; Use(u);", "SS200", "'u' no longer has a value")]
    [InlineData("U u = new Bad(1); Use(u); bool b = u is Bad;", "SS200", "'u' no longer has a value")]
    [InlineData("Node n = new Node(1); bool b = true; if (b) { U u = n; } n.N = 2;", "SS204", "'n'")]
    [InlineData("static U F(in U u) => u;", "SS210", "'u' cannot be given away", true)]
    [InlineData("static U F(in U u) { U v = u; return v; }", "SS209", "'u'", true)]
    public void What_moved_cannot_be_used(string code, string id, string message, bool isMember = false) =>
        AssertError(isMember ? $"static class More {{ {code} }} " + InMain("") : InMain(code), id, message);

    // Case types

    private const string Expected = "of a union; it must be a number, bool, char, enum, struct or a sealed class of the program without '?'";
    private const string IntoStruct = Expected + "; put it into a struct, in a field with '?'";

    [Theory]
    [InlineData("Node?", Expected + "; null would make an empty union, so add a case of its own for 'nothing'")]
    [InlineData("Box<int>?", Expected + "; null would make an empty union")]
    [InlineData("int[]", IntoStruct)]
    [InlineData("int[]?", IntoStruct)]
    [InlineData("Node?[]", IntoStruct)]
    [InlineData("string", IntoStruct)]
    [InlineData("string?", IntoStruct)]
    [InlineData("System.Collections.Generic.List<int>", IntoStruct)]
    [InlineData("System.Collections.Generic.List<int>?", IntoStruct)]
    [InlineData("System.Text.StringBuilder", IntoStruct)]
    [InlineData("SafeSharp.Locked<int>", Expected)]
    [InlineData("SafeSharp.FileReader", Expected)]
    [InlineData("SafeSharp.Ok<string>", Expected + "; this struct has no value to start with")]
    [InlineData("U", Expected)]
    [InlineData("Copied", Expected)]
    [InlineData("SafeSharp.Option<int>", Expected)]
    public void Cannot_be_a_case(string type, string message)
    {
        var diagnostics = Errors($"union W(Bad, {type}); " + InMain(""));

        var error = Assert.Single(diagnostics);
        Assert.Equal("SS100", error.Code);
        Assert.StartsWith($"not supported: case type '{type}' {message}", error.Message);
        if (message == Expected)
        {
            Assert.EndsWith("without '?'", error.Message);
        }
    }

    [Theory]
    [InlineData("Node[]", "SS212")] // The error about the array itself.
    [InlineData("int?", "SS100")]
    [InlineData("Good?", "SS100")]
    [InlineData("object", "SS100")]
    public void Cannot_be_a_type_anywhere(string type, string code) => AssertError($"union W(Bad, {type}); " + InMain(""), code);

    [Theory]
    [InlineData("class Open { } union W(Open, int);")]
    [InlineData("abstract class Open { } union W(Open, int);")]
    [InlineData("interface Open { } union W(Open, int);")]
    [InlineData("sealed record class Open(int A); union W(Open, int);")]
    [InlineData("union W<T>(Box<T>, int);")]
    [InlineData("union W<T>(T, int) where T : class;")]
    public void Only_sealed_classes_and_values_can_be_a_case(string types) => AssertError(types + InMain(""), "SS100");

    /// <summary>What the way out in the message says must work.</summary>
    [Fact]
    public void Everything_can_be_in_a_struct() => Verify(
        "struct A { public int[]? V; } struct B { public System.Collections.Generic.List<int>? V; } struct C { public string? V; } struct D { } union W(A, B, C, D, Node); "
        + InMain("W w = new A { V = new int[2] }; w = new B(); w = new C(); w = new D(); w = new Node(1);"));

    // Never null, never empty

    [Theory]
    [InlineData("U u = null!;")]
    [InlineData("U u = (Node)null!;")]
    [InlineData("U u = default(Node)!;")]
    [InlineData("U u = new U(null!);")]
    [InlineData("Use(null!);")]
    public void Null_is_no_value(string body) => AssertError(
        InMain(body), "SS212", "a union is never empty, so null cannot be its value; compare with null before, or add a case for 'nothing'");

    [Theory]
    [InlineData("Node? n = null; U u = n;")]
    [InlineData("Node? n = null; U u = n!;")]
    [InlineData("Node? n = null; U u = new U(n!);")]
    [InlineData("Node? n = null; U u = (U)n!;")]
    [InlineData("var g = new Good(null); U u = g.Value!;")]
    [InlineData("bool b = true; U u = b ? new Node(1) : null!;")]
    public void What_can_be_null_is_no_value(string body) => AssertError(InMain(body), "SS212", "compare it with null before");

    [Theory]
    [InlineData("U u = default;", "the default value of type 'U'")]
    [InlineData("U u = default(U);", "the default value of type 'U'")]
    [InlineData("Use(default);", "the default value of type 'U'")]
    [InlineData("var h = new Holder(default);", "the default value of type 'U'")]
    [InlineData("U u = new U();", "an empty union")]
    [InlineData("U u = new();", "an empty union")]
    [InlineData("Late();", "the default value of")]
    public void Is_never_empty(string body, string message) => AssertError(
        "" + InMain(body).Replace("static int Main", "static int Late(U u = default) => 1; static int Main", StringComparison.Ordinal), "SS100", message);

    [Theory]
    [InlineData("var a = new U[3];")]
    [InlineData("U[]? a = null;")]
    [InlineData("var a = new System.Collections.Generic.List<U>();")]
    [InlineData("var a = new System.Collections.Generic.Dictionary<int, U>();")]
    [InlineData("var a = new System.Collections.Generic.Dictionary<U, int>();")]
    [InlineData("var a = new SafeSharp.Locked<U>(new Bad(1));")]
    [InlineData("SafeSharp.Option<U> a = new SafeSharp.None();")]
    [InlineData("Any<U>(new Bad(1));")]
    [InlineData("var a = new Box<U>();")]
    [InlineData("U? a = null;")]
    public void Cannot_be_a_part_of_an_array_or_a_type_argument(string body) =>
        AssertError(InMain(body), "SS100", "'U' is a union with an object or array", "use a class with a field of type 'U' here");

    /// <summary>Their messages do not say that they have an object.</summary>
    [Theory]
    [InlineData("var a = new Shared[3];")]
    [InlineData("var a = new System.Collections.Generic.List<Shared>();")]
    [InlineData("var a = new System.Collections.Generic.List<Copied>();")]
    [InlineData("Shared s = default;")]
    [InlineData("Any<Copied>(1);")]
    public void Unions_without_objects_keep_their_messages(string body)
    {
        AssertError(InMain(body), "SS100");
        Assert.DoesNotContain(Errors(InMain(body)), d => d.Message.Contains("because", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("struct A { public U V; }")]
    [InlineData("struct A { public U V { get; set; } }")]
    [InlineData("struct A { Node? _n; U _u; }")]
    public void Cannot_be_in_a_struct(string type) => AssertError(type + InMain(""), "SS100", "in a struct; use a class for 'A'");

    [Theory]
    [InlineData("U u = new Bad(1); string t = $\"{u}\";", "in an interpolated string")]
    [InlineData("U u = new Bad(1); string t = \"\" + u;", "as an operand of '+' for strings")]
    [InlineData("U u = new Bad(1); u += 1;", "use 'a = a + b', which moves the union")]
    [InlineData("U u = new Bad(1); U v = u; U w; w = v = u;", "as a value")]
    [InlineData("int i = 1; U u = i switch { 1 => new Bad(1), _ => new Node(1) };", "a 'switch' expression that gives a value of type 'U'")]
    public void Has_no_text_and_is_no_value_of_an_assignment(string body, string message)
    {
        AssertError(InMain(body), "SS100", message);
        Assert.DoesNotContain(Errors(InMain(body)), d => d.Message.Contains("use its fields", StringComparison.Ordinal));
    }

    // Fields

    [Theory]
    [InlineData("public U F; public K() { F = new Bad(1); }")]
    [InlineData("public U F { get; } public K() { F = new Node(1); }")]
    [InlineData("public U F { get; set; } public K(U f) { F = f; }")]
    [InlineData("public U F; public K(bool b) { if (b) { F = new Bad(1); } else { F = new Node(1); } }")]
    [InlineData("public U F; public K() { F = new Bad(1); F = new Node(1); }")]
    [InlineData("public U F = new Bad(1);")]
    [InlineData("public U F = new Bad(1); public K() { if (F is Bad) { F = new Node(1); } }")]
    [InlineData("public U F; public K() { F = new Bad(1); bool b = F is Bad; }")]
    public void A_field_can_get_its_value_in_the_constructor(string members)
    {
        string source = $"sealed class K {{ {members} }} " + InMain("");

        Assert.DoesNotContain("= zero Val<U>", Lower(source));
        Verify(source);
    }

    [Theory]
    [InlineData("public U F;", "yet")]
    [InlineData("public U F { get; set; }", "yet")]
    [InlineData("public U F { get; } = new Bad(1); public U G; ", "yet")]
    [InlineData("public U F; public K() { }", "yet")]
    [InlineData("public U F; public K(bool b) { if (b) { F = new Bad(1); } }", "on every path")]
    [InlineData("public U F; public K(bool b) { if (b) { return; } F = new Bad(1); }", "yet")]
    [InlineData("public U F; public K() { bool b = F is Bad; F = new Bad(1); }", "yet")]
    [InlineData("public U F; public K() { int i = F.Id(); F = new Bad(1); }", "yet")]
    [InlineData("public U F; public K() { U u = F; F = new Bad(1); }", "yet")]
    [InlineData("public U F; public K() { Read(in F); F = new Bad(1); } static void Read(in U u) { }", "yet")]
    [InlineData("public U F; public K() { F = new Bad(1); } public K(int i) { }", "yet")]
    public void A_field_needs_a_value(string members, string message) =>
        AssertError($"sealed class K {{ {members} }} " + InMain(""), "SS211", "the field '", "has not been assigned " + message);

    /// <summary>An object initializer comes after the constructor, as for a field with an object.</summary>
    [Fact]
    public void An_object_initializer_gives_a_field_no_first_value() =>
        AssertError("sealed class K { public U F; } " + InMain("var k = new K { F = new Bad(1) };"), "SS211", "the field 'F' has not been assigned yet");

    [Fact]
    public void A_generic_class_needs_a_value_as_well()
    {
        AssertError("sealed class K<T> { public U F; } " + InMain(""), "SS211", "'F'");
        AssertError("sealed class K<T> { public U F; public K() { } } " + InMain(""), "SS211", "'F'");
        Verify("sealed class K<T> { public U F; public K(U f) { F = f; } } " + InMain("var k = new K<int>(new Node(1)); var l = new K<Node>(new Bad(1));"));
    }

    /// <summary>The rule of ADR-0039, although the message of the analysis would do as well.</summary>
    [Theory]
    [InlineData("Copied")]
    [InlineData("Shared")]
    [InlineData("SafeSharp.Option<string>")]
    public void A_field_for_a_union_without_objects_needs_an_initializer(string type) => AssertError(
        $"sealed class K {{ public {type} F; public K({type} f) {{ F = f; }} }} " + InMain(""), "SS100", "without an initializer; it would start as an empty union");

    // Declarations

    /// <summary>Which unions move does not depend on the order in which they are declared or used, also if they contain themselves.</summary>
    [Fact]
    public void Finds_unions_with_objects_in_every_order()
    {
        string[] types =
        [
            "union A(Leaf, Tree);",
            "sealed class Tree { public A Left; public B Right; public Tree(A left, B right) { Left = left; Right = right; } }",
            "union B(Pair, Leaf);",
            "struct Pair { public Tree? First; public Part Rest; }",
            "struct Part { public Tree? Second; public Leaf Inner; }",
        ];
        string[] uses = ["A a = new Leaf(); var a2 = a;", "B b = new Leaf(); var b2 = b;", "Tree? t = null; var t2 = t;", "C c = new Leaf(); var c2 = c; var c3 = c;"];
        foreach (var order in Permutations(types.Length))
        {
            foreach (var used in Permutations(uses.Length))
            {
                var symbols = Prepare(Source(used), out var sink, withTypes: false);
                _ = RoslynFrontend.LowerMethods(symbols, sink);

                Assert.Empty(sink.ToSorted());
                Assert.Equal(["A", "B", "Pair", "Part"], Moved(symbols));
                Assert.Equal(["i32 tag", "Val<Leaf> case1", "Own<Tree>? case2"], FieldsOf(symbols, "A"));
            }

            Assert.Empty(Errors(Source([0, 1, 2, 3]), withTypes: false));

            string Source(int[] used) => "union C(Leaf, int); struct Leaf { public int N; } " + string.Concat(order.Select(i => types[i]))
                + $"static class Program {{ static int Main() {{ {string.Concat(used.Select(i => uses[i]))} return 0; }} }}";
        }
    }

    [Fact]
    public void A_generic_union_can_have_objects()
    {
        const string Generic = "union W<T>(Box<T>, Some<T>) where T : unmanaged; struct Some<T> where T : unmanaged { public T V; } union Plain<T>(Some<T>, bool) where T : unmanaged; ";
        string source = Generic + "sealed class K<T> where T : unmanaged { W<T> _w; public K(W<T> w) { _w = w; } } "
            + InMain("W<int> a = new Box<int>(); W<int> b = a; W<bool> c = new Some<bool>(); Plain<int> p = true; Plain<int> q = p; q = p; var k = new K<int>(b);");
        var symbols = Prepare(source, out var sink);
        _ = RoslynFrontend.LowerMethods(symbols, sink);

        Assert.Empty(sink.ToSorted());
        Assert.Equal(["Good", "U", "W<bool>", "W<int>"], Moved(symbols).Where(n => !n.Contains("unmanaged", StringComparison.Ordinal)));
        Assert.Equal(["i32 tag", "Own<Box<int>>? case1", "Val<Some<int>> case2"], FieldsOf(symbols, "W<int>"));
        Verify(source);
        AssertError(Generic + InMain("W<int> a = new Box<int>(); W<int> b = a; W<int> c = a;"), "SS200", "'a'");
    }

    /// <summary>C# itself has no two cases that differ only in what can be null, but converts one into the other with a warning.</summary>
    [Theory]
    [InlineData("Box<Node?>", "Box<Node>")]
    [InlineData("Box<Node>", "Box<Node?>")]
    public void The_type_argument_of_a_case_keeps_its_question_mark(string declared, string given)
    {
        Verify($"union W({declared}, int); " + InMain($"W w = new {declared}();"));
        AssertError($"union W({declared}, int); " + InMain($"W w = new {given}();"), "SS212", "the '?' of a type argument cannot change");
    }

    [Fact]
    public void Types_that_grow_without_end_are_too_complex() => AssertError(
        "union W<T>(Box<T>, Grown<T>) where T : unmanaged; struct Wrap<T> where T : unmanaged { public T V; } sealed class Grown<T> where T : unmanaged { public W<Wrap<T>> Next; public Grown(W<Wrap<T>> next) { Next = next; } } "
        + InMain("W<int> w = new Box<int>();"), "SS103");

    [Theory]
    [InlineData(1_023, false)]
    [InlineData(1_024, true)]
    public void The_number_of_cases_is_limited(int count, bool isTooLarge)
    {
        string source = string.Concat(Enumerable.Range(0, count).Select(i => $"sealed class C{i} {{ }} ")) + $"union W({string.Join(", ", Enumerable.Range(0, count).Select(i => $"C{i}"))}); " + InMain("W w = new C7();");

        AssertLimit(source, isTooLarge, "union 'W'");
    }

    /// <summary>A union has the fields of all its cases, and one for each object.</summary>
    [Theory]
    [InlineData(1_022, false)]
    [InlineData(1_023, true)]
    public void The_fields_of_all_cases_count(int count, bool isTooLarge)
    {
        string source = $"struct Large {{ public Node? N; {string.Concat(Enumerable.Range(1, count - 2).Select(i => $"public int F{i}; "))} }} union W(Large, Node); sealed class K {{ public W F; public int N; public K(W f) {{ F = f; }} }} " + InMain("W w = new Node(1);");

        // The class has one field more than the union: 1 for the tag, those of the struct, 1 for the object, 1 for itself.
        AssertLimit(source, isTooLarge, "'K'");
    }

    [Fact]
    public void A_replaced_union_can_contain_the_objects_of_its_cases()
    {
        var symbols = Prepare("sealed class Other { } sealed class Deep { public U F; public Deep(U f) { F = f; } } union W(Deep, int); " + InMain("W w = 1; var o = new Other();"), out _);
        MirType Of(string name) => MirType.Owner(symbols.Classes.Single(c => c.Name == name).Id);
        ITypeSymbol Symbol(string name) => symbols.Methods.Select(m => m.Method).First(m => m.Name == "Main").ContainingAssembly.GetTypeByMetadataName(name)!;

        Assert.True(symbols.CanContain(Symbol("U"), Of("Node")));
        Assert.True(symbols.CanContain(Symbol("W"), Of("Node")));
        Assert.True(symbols.CanContain(Symbol("Deep"), Of("Node")));
        Assert.False(symbols.CanContain(Symbol("W"), Of("Other")));
        Assert.False(symbols.CanContain(Symbol("U"), Of("Deep")));
    }

    private static IEnumerable<int[]> Permutations(int count) => count == 0 ? [[]]
        : Permutations(count - 1).SelectMany(p => Enumerable.Range(0, count).Select(i => (int[])[.. p[..i], count - 1, .. p[i..]]));

    private static string InMain(string body) => $$"""
        sealed class Holder { public U F; public Holder(U f) { F = f; } }
        static class Program
        {
            static void Use(U u) { } static U Id(U u) => u; static int Any<T>(T value) => 1;
            static int Main() { {{body}} return 0; }
        }
        """;

    private static IEnumerable<string> Moved(ProgramSymbols symbols) =>
        symbols.Classes.Where(c => c.IsStruct && symbols.IsMovedStruct(MirType.Struct(c.Id))).Select(c => c.Name).Order(StringComparer.Ordinal);

    private static IEnumerable<string> FieldsOf(ProgramSymbols symbols, string name) => symbols.Classes.Single(c => c.Name == name).Fields.Select(f => $"{NameOf(symbols, f.Type)} {f.Name}");

    private static string NameOf(ProgramSymbols symbols, MirType type) => type.Kind switch
    {
        MirTypeKind.Nullable => NameOf(symbols, type.Element!) + "?",
        MirTypeKind.Owner => $"Own<{symbols.Classes[type.Class.Index].Name}>",
        MirTypeKind.Struct => $"Val<{symbols.Classes[type.Class.Index].Name}>",
        _ => type == MirType.Int32 ? "i32" : type.ToString(),
    };

    private static string LowerMain(string body)
    {
        string mir = Lower(InMain(body));
        return mir[mir.IndexOf("fn Program.Main()", StringComparison.Ordinal)..].Split("\nfn ")[0];
    }

    /// <summary>The MIR before its verification, so that a test shows what this stage does.</summary>
    private static string Lower(string source)
    {
        var symbols = Prepare(source, out var sink);
        var methods = RoslynFrontend.LowerMethods(symbols, sink);
        Assert.Empty(sink.ToSorted());
        return MirPrinter.Print(ProgramOf(symbols, methods)).ReplaceLineEndings("\n");
    }

    private static MirProgram ProgramOf(ProgramSymbols symbols, IEnumerable<MirMethod> methods)
    {
        MirMethod[] all = [.. methods];
        return new MirProgram(symbols.Classes, [.. all], all.Single(m => m.Name == "Program.Main()").Id);
    }

    /// <summary>All stages up to the MIR for the backend.</summary>
    private static void Verify(string source) => Assert.Empty(Errors(source));

    private static SafeSharp.IR.CompilerDiagnostic[] Errors(string source, bool withTypes = true) =>
        [.. RoslynFrontend.Compile("p.cs", source + (withTypes ? Types : "")).Diagnostics.Where(d => d.Severity == SafeSharp.IR.DiagnosticSeverity.Error)];

    private static void AssertLimit(string source, bool isTooLarge, string what)
    {
        if (isTooLarge)
        {
            AssertError(source, "SS103", what);
        }
        else
        {
            Verify(source);
        }
    }

    private static void AssertError(string source, string code, params string[] messages)
    {
        var diagnostics = Errors(source);

        Assert.NotEmpty(diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Code.StartsWith("CS", StringComparison.Ordinal) || d.Code == "SS900");
        Assert.Contains(diagnostics, d => d.Code == code && messages.All(m => d.Message.Contains(m, StringComparison.Ordinal)));
    }

    private static ProgramSymbols Prepare(string source, out DiagnosticSink sink, bool withTypes = true)
    {
        var tree = CSharpProgram.Parse(SourceText.From(source + (withTypes ? Types : "")), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
        sink = new DiagnosticSink("p.cs");
        var valid = SubsetValidation.Run(compilation, [tree], sink);
        Assert.Empty(sink.ToSorted());
        return new ProgramSymbols(compilation, valid!.Types, valid.Bodies);
    }
}
