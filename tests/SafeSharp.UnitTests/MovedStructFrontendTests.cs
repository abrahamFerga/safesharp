using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Structs with an object or array in a field, which move as objects do, see ADR-0030.</summary>
public class MovedStructFrontendTests
{
    private const string Types = """

        sealed class Node { public int N; public Node? Next; public Node(int n) { N = n; } }
        struct S
        {
            public Node? Value; public string? Text; public int Count;
            public S(Node? value, int count) { Value = value; Count = count; }
            public void Bump() { Count++; }
            public int Plus(int x) => Count + x;
            public readonly int Sum() => Count;
            public Node? Get() => Value;
            public static S operator +(S a, int b) => a;
        }
        struct Outer { public S Inner; public readonly S Fixed; public int Depth; }
        sealed class Holder
        {
            public S F; public readonly S R; public S P { get; set; } public Outer Q { get; set; }
            public int Reset() { F = default; P = default; return 1; }
            public ref readonly S View => ref F;
            public S Make() => new S(null, 1);
        }
        """;

    private const string Zero = "zero Val<S>";

    // Moving

    [Theory]
    [InlineData("S s = default; var t = s; return t.Count;", "_3 = move _1", "_2 = move _3")]
    [InlineData("S s = default; S t = default; t = s; return t.Count;", "_3 = move _1", "_2 = move _3")]
    [InlineData("S s = default; Use(s); return 0;", "_2 = move _1", "call Program.Use(Val<S>) [move _2]")]
    [InlineData("S s = default; s = Id(s); return 0;", "_2 = move _1", "_1 = move _3")]
    [InlineData("var h = new Holder(); var t = h.F; return 0;", "_4 = take _1.0", "_3 = move _4")]
    [InlineData("var h = new Holder(); h.F = new S(null, 1); return 0;", "replace _1.0 = move _3")]
    [InlineData("var h = new Holder(); h.P = default; return 0;", "replace _1.2 = " + Zero)]
    [InlineData("var o = new Outer(); var n = o.Inner.Value; return 0;", "_3 = take _1.0.0", "_2 = move _3")]
    [InlineData("S s; s.Value = null; s.Text = null; s.Count = 1; return s.Count;", "_1 = " + Zero, "replace _1.0 = null Own<Node>?", "_1.2 = const 1")]
    [InlineData("var s = new S { Value = new Node(1), Count = 2 }; return s.Count;", "= " + Zero)]
    [InlineData("var s = new S(); return s.Count;", "_1 = " + Zero)]
    [InlineData("S s = default; s = s + 1; return 0;", "_2 = move _1", "call S.op_Addition(Val<S>,i32) [move _2, const 1]")]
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

        Assert.DoesNotContain("copy _1\n", main);
        Assert.DoesNotContain("share _1\n", main);
    }

    /// <summary>C# finds the object around a place before it evaluates the value, but does not look at what the assignment replaces.</summary>
    [Theory]
    [InlineData("var t = x.Inside!.Q.Inner; x.Inside.Q.Inner = default; return 0;", "check _1.0!\n", "replace _1.0!.0.0 = zero Val<S>")]
    [InlineData("var t = x.Inside!.Q.Inner.Value; x.Inside.Q.Inner.Value = null; return 0;", "check _1.0!\n", "replace _1.0!.0.0.0 = null Own<Node>?")]
    [InlineData("x.Inside!.Q.Depth = 3; return 0;", "check _1.0!!.0.2\n", "_1.0!!.0.2 = const 3")]
    public void An_assignment_does_not_use_what_it_replaces(string body, params string[] expected)
    {
        string mir = Lower("struct Around { public Inside? Inside; } sealed class Inside { public Outer Q; } static class Program { static int Main() { Around x = default; " + body + " } }");

        Assert.All(expected, e => Assert.Contains(e, mir));
    }

    [Fact]
    public void A_discarded_place_is_not_moved()
    {
        string main = LowerMain("S s = default; var h = new Holder(); _ = s; _ = h.F; _ = h.P; return s.Count;");

        Assert.DoesNotContain("move _1\n", main);
        Assert.DoesNotContain("take", main);
    }

    [Fact]
    public void A_parameter_reference_can_take_a_struct_out_but_in_cannot()
    {
        Assert.Contains("take *_1", Lower("static class Program { static int Main() => 0; static S Out(ref S s) { var t = s; s = default; return t; } }"));
        AssertError("static class Program { static int Main() => 0; static S Out(in S s) { var t = s; return t; } }", "SS209", "'s' cannot be moved from here");
    }

    [Fact]
    public void An_element_on_the_way_cannot_give_a_struct_away() => AssertError(
        InMain("var a = new Holder?[1]; a[0] = new Holder(); var t = a[0]!.F; return 0;"), "SS210", "puts 'default' in its place");

    [Fact]
    public void A_copy_as_a_result_names_the_way_out() => AssertError(
        "sealed class K { S _s; public S Current => _s; } " + InMain("return 0;"), "SS210", "'_s' cannot be given away", "ref readonly");

    /// <summary>The variable can be moved between two calls, and what it had is released before the call.</summary>
    [Theory]
    [InlineData("while (Fill(out var s)) { Use(s); } return 0;")]
    [InlineData("S s = default; Use(s); Fill(out s); return s.Count;")]
    [InlineData("Outer o = default; Fill(out o.Inner); return o.Depth;")]
    public void A_variable_is_zero_before_each_out_argument(string body)
    {
        string main = LowerMain(body);

        Assert.Matches(@"(_[\d.]+) = zero Val<S>\n +_\d+ = borrow exclusive \1\n +_\d+ = call Program\.Fill\(out Val<S>\)", main);
        Assert.DoesNotContain("take", main);
    }

    [Theory]
    [InlineData("public readonly int A() { var x = N; return 1; }", "'N' cannot be moved from here")]
    [InlineData("public readonly int A() { var x = Part; return 1; }", "'Part' cannot be moved from here")]
    [InlineData("public readonly int A() { var x = Part.Value; return 1; }", "'Part.Value' cannot be moved from here")]
    public void A_readonly_method_cannot_give_a_part_away(string method, string message) => AssertError(
        $"struct R {{ public Node? N; public S Part; {method} }} " + InMain("return 0;"), "SS209", message);

    // Properties and methods

    [Fact]
    public void A_part_of_a_property_is_used_in_its_place()
    {
        string main = LowerMain("var h = new Holder(); h.P.Value!.N = 2; return h.P.Count + h.P.Value.N + h.Q.Inner.Count + h.P.Sum();");

        Assert.Contains("_1.2.0!!.0 = const 2", main);
        Assert.Contains("copy _1.2.2", main);
        Assert.Contains("copy _1.3.0.2", main);
        Assert.Contains("borrow shared _1.2\n", main);
        Assert.DoesNotContain("take", main);
    }

    [Theory]
    [InlineData("var h = new Holder(); h.P.Bump(); return 0;", "'Bump' on 'h.P'", "a property gives a copy")]
    [InlineData("var h = new Holder(); h.Q.Inner.Bump(); return 0;", "'Bump' on 'h.Q.Inner'", "a property gives a copy")]
    [InlineData("var h = new Holder(); h.R.Bump(); return 0;", "'Bump' on 'h.R'", "read-only")]
    [InlineData("var h = new Holder(); h.View.Bump(); return 0;", "'Bump' on 'h.View'", "read-only")]
    [InlineData("var o = new Outer(); o.Fixed.Bump(); return 0;", "'Bump' on 'o.Fixed'", "read-only")]
    [InlineData("S s = default; ref readonly S r = ref s; r.Bump(); return 0;", "'Bump' on 'r'", "read-only")]
    [InlineData("var h = new Holder(); return h.P.Plus(h.Reset());", "'Plus' on 'h.P'", "before it evaluates the arguments")]
    public void A_hidden_copy_is_rejected(string body, params string[] messages) => AssertError(InMain(body), "SS100", messages);

    [Fact]
    public void A_hidden_copy_of_this_is_rejected() => AssertError(
        "struct R { public Node? N; public readonly int A() => B(); public int B() { N = null; return 1; } } " + InMain("return 0;"), "SS100", "'B' on 'this'");

    /// <summary>
    /// The same for a struct without objects inside one of them. If an argument can change something, C# has a copy of what is around it.
    /// </summary>
    [Theory]
    [InlineData("o.Auto.At.Get(Clear(ref o))", "copy _1.0.1", true)]
    [InlineData("o.Auto.At.Look(Clear(ref o))", "copy _1.0.1", true)]
    [InlineData("o.Auto.At.Look(o.Auto.Number)", "copy _1.0.1", false)]
    [InlineData("o.Fixed.Get(Clear(ref o))", "copy _1.1", true)]
    [InlineData("o.Fixed.Look(Clear(ref o))", "copy _1.1", false)]
    public void A_struct_in_a_hidden_copy_is_copied_before_the_arguments(string call, string copy, bool isCopied)
    {
        string mir = Lower($$"""
            struct Pt { public int X; public int Get(int y) => X + y; public readonly int Look(int y) => X + y; }
            struct Part { public Node? N; public Pt At; public int Number; }
            struct All { public Part Auto { get; set; } public readonly Pt Fixed; }
            static class Program { static int Clear(ref All o) { o = default; return 1; } static int Main() { All o = default; return {{call}}; } }
            """);

        string main = mir[mir.IndexOf("fn Program.Main()", StringComparison.Ordinal)..];
        int found = main.IndexOf(copy + "\n", StringComparison.Ordinal);
        Assert.Equal(isCopied, found >= 0);
        Assert.True(found < main.IndexOf("call Program.Clear", StringComparison.Ordinal) || !isCopied);
    }

    [Theory]
    [InlineData("var h = new Holder(); h.F.Bump(); return h.F.Plus(h.Reset());", "borrow exclusive _1.0\n", "borrow shared _1.0\n")]
    [InlineData("var h = new Holder(); return h.P.Plus(h.F.Count + 1) + h.R.Plus(1) + h.R.Sum();", "borrow shared _1.2\n", "borrow shared _1.1\n")]
    [InlineData("var h = new Holder(); h.Make().Bump(); return new S(null, 4).Plus(1);", "call Holder.Make()", "borrow exclusive _4\n")]
    public void Other_calls_use_the_place_itself(string body, params string[] expected)
    {
        string main = LowerMain(body);
        Assert.All(expected, e => Assert.Contains(e, main));
        Assert.DoesNotContain("take", main);
    }

    /// <summary>C# has the copy of a readonly field before it evaluates the arguments, so the analysis has to see a loan from then on.</summary>
    [Fact]
    public void A_readonly_struct_is_lent_before_the_arguments() => Assert.Matches(
        @"(_\d+) = borrow shared \*_\d+\n(.*\n)*.*call Holder\.Reset(.*\n)*.*borrow shared \*\1\n",
        LowerMain("var h = new Holder(); return h.View.Plus(h.Reset());"));

    [Fact]
    public void A_method_lends_an_object_of_its_struct()
    {
        string mir = Lower("""
            struct R
            {
                Node? _v;
                public readonly Node? Get() => _v;
                public Node? V => _v;
                public Node? Take() { var v = _v; _v = null; return v; }
                public int Number() => _v!.N;
            }
            static class Program { static int Main() { R r = default; r.V!.N = 1; return r.Get()!.N; } }
            """);

        Assert.Contains("fn R.Get() lending shared -> lent in Own<Node>?", mir);
        Assert.Contains("fn R.get_V() lending exclusively -> lent ref Own<Node>?", mir);
        Assert.Contains("_1: in Val<R> (param this)", mir);
        Assert.Contains("_1: ref Val<R> (param scoped this)", mir);
        Assert.Contains("_1: in Val<R> (param scoped this)", mir);
        Assert.Contains("take *_1.0", mir);
    }

    // Order of evaluation

    [Theory]
    [InlineData("var s = new S(new Node(1), 1); s.Value!.N = Replace(ref s); return 0;", "= hold _1.0\n")]
    [InlineData("var h = new Holder(); h.F.Value!.N = ReplaceIn(ref h); return 0;", "= hold _1.0.0\n")]
    [InlineData("var h = new Holder(); h.F.Value!.N = h.Reset(); return 0;", "= hold _1.0.0\n")]
    public void An_object_is_held_while_its_struct_can_be_replaced(string body, string expected) => Assert.Contains(expected, LowerMain(body));

    [Theory]
    [InlineData("S s = default; S t = default; return (s = t).Count;", "as a value")]
    [InlineData("S s = default; S t; S u; u = t = s; return 0;", "as a value")]
    [InlineData("S s = default; return (s += 1).Count;", "use 'a = a + b'")]
    [InlineData("S s = default; s += 1; return 0;", "use 'a = a + b'")]
    public void An_assignment_is_no_value(string body, string message) => AssertError(InMain(body), "SS100", message);

    // Declarations

    /// <summary>Which structs move does not depend on the order in which they are declared or used.</summary>
    [Fact]
    public void Finds_structs_with_objects_in_every_order()
    {
        string[] types = ["struct A { public X? Value; }", "struct B { public A Inner; }", "sealed class X { public B Back; }", "struct C { public B Inner; public int N; }"];
        string[] uses = ["A a = default; var a2 = a;", "B b = default; var b2 = b;", "X? x = null; var x2 = x;", "C c = default; var c2 = c;"];
        foreach (var order in Permutations(4))
        {
            foreach (var used in Permutations(4))
            {
                var symbols = Prepare(string.Concat(order.Select(i => types[i])) + $"static class Program {{ static int Main() {{ {string.Concat(used.Select(i => uses[i]))} return 0; }} }}", out var sink);
                var methods = RoslynFrontend.LowerMethods(symbols, sink);
                Assert.False(sink.HasErrors);
                Assert.Equal(["A", "B", "C"], symbols.Classes.Where((_, i) => symbols.IsMovedStruct(MirType.Struct(new ClassId(i)))).Select(c => c.Name).Order());
                Assert.DoesNotContain("copy", Print(symbols, methods));
            }
        }
    }

    [Theory]
    [InlineData("Node", "V", "declare it as 'Node?'")]
    [InlineData("int[]", "V", "declare it as 'int[]?'")]
    [InlineData("Node?[]", "V { get; set; }", "declare it as 'Node?[]?'")]
    [InlineData("System.Collections.Generic.List<int>", "V", "declare it as 'System.Collections.Generic.List<int>?'")]
    public void An_object_in_a_struct_must_be_nullable(string type, string name, string message) => AssertError(
        $"struct A {{ public {type} {name}{(name == "V" ? ";" : "")} }} " + InMain("return 0;"), "SS212", "a struct can be created without a constructor", message);

    [Theory]
    [InlineData("SafeSharp.Locked<int>? V;")]
    [InlineData("SafeSharp.Locked<int> V { get; set; }")]
    [InlineData("SafeSharp.Result<int, int> V;")]
    [InlineData("SafeSharp.Ok<string> V;")]
    public void Some_types_cannot_be_in_a_struct(string member) => AssertError(
        $"struct A {{ public {member} }} " + InMain("return 0;"), "SS100", "in a struct; use a class for 'A'");

    [Fact]
    public void A_resource_cannot_be_in_a_struct() => AssertError(
        "struct A { public SafeSharp.FileReader V; } " + InMain("return 0;"), "SS100", "a resource can only be in a variable");

    [Theory]
    [InlineData("var a = new S[3]; return a.Length;")]
    [InlineData("S[]? a = null; return 0;")]
    [InlineData("var a = new System.Collections.Generic.List<S>(); return 0;")]
    [InlineData("var a = new System.Collections.Generic.Dictionary<int, S>(); return 0;")]
    [InlineData("var a = new System.Collections.Generic.Dictionary<S, int>(); return 0;")]
    [InlineData("var a = new System.Collections.Generic.KeyValuePair<int, S>(1, default); return 0;")]
    [InlineData("var a = new SafeSharp.Locked<S>(default); return 0;")]
    [InlineData("SafeSharp.Result<S, int> a = new SafeSharp.Ok<S>(default); return 0;")]
    [InlineData("return Any<S>(default);")]
    [InlineData("var a = new Box<S>(); return 0;")]
    [InlineData("SafeSharp.Threads.Run(2, new Work(), 1); return 0;", "'Work' is a struct with an object")]
    public void Cannot_be_a_part_of_an_array_or_a_type_argument(string body, string message = "'S' is a struct with an object or array") =>
        AssertError("sealed class Box<T> { public int X; } struct Work : SafeSharp.IWork<int> { public Node? N; public void Run(int thread, in int shared) { } } " + InMain(body), "SS100", message, "use a class here");

    [Theory]
    [InlineData("S s = default; string t = $\"{s}\"; return 0;", "SS100", "use its fields")]
    [InlineData("S s = default; string t = \"\" + s; return 0;", "SS100", "use its fields")]
    [InlineData("S s = default; S t = default; return s.Equals(t) ? 1 : 0;", "SS206", "Equals")]
    [InlineData("S s = default; return s.GetHashCode();", "SS206", "GetHashCode")]
    [InlineData("S? s = null; return 0;", "SS100", "can be nullable")]
    public void Has_no_equality_text_or_null(string body, string code, string message) => AssertError(InMain(body), code, message);

    [Fact]
    public void Cannot_be_in_a_ref_struct() => AssertError("ref struct A { public Node? N; } " + InMain("return 0;"), "SS100", "'ref'");

    [Fact]
    public void A_property_with_two_bodies_would_copy() => AssertError(
        "sealed class K { S _s; public S P { get { return new S(); } set { _s = value; } } } " + InMain("return 0;"), "SS100", "reading it would copy an object");

    /// <summary>A field that the constructor leaves out has no object.</summary>
    [Fact]
    public void Constructors_start_with_zero()
    {
        string mir = Lower("""
            struct R { public Node? N; public S Part; public int C; public R(int c) { C = c; } }
            sealed class K { public S F; public S Auto { get; } }
            static class Program { static int Main() { var k = new K(); return new R(1).C; } }
            """);

        Assert.Contains("(local N)", mir);
        Assert.Contains("= null Own<Node>?", mir);
        Assert.Contains($"new K({Zero}, {Zero})", mir);
        Assert.Matches(@"_0 = new R\(move _\d+, move _\d+, copy _\d+\)", mir);
    }

    /// <summary>The way out that a message names must be one that C# allows at this place.</summary>
    [Theory]
    [InlineData("struct D { Node? _n; S _s; public D Add() => this; }", "SS210", "the caller use its own variable")]
    [InlineData("struct D { Node? _n; S _s; public S Part => _s; }", "SS210", "the caller use its own variable")]
    [InlineData("static class D { static S G(in S s) => s; }", "SS210", "; return a reference with 'ref readonly'")]
    [InlineData("sealed class D { S P { get; } S G() => P; }", "SS210", "make it a field and return a reference with 'ref readonly'")]
    [InlineData("sealed class D { S P { get; set; } S G() => P; }", "SS210", "copy the object in the struct; move the struct into a variable")]
    [InlineData("sealed class D { S _s; S G() => _s; }", "SS210", "return a reference with 'ref readonly', or move the struct into a variable")]
    [InlineData("sealed class D { readonly S _s; S G() => _s; }", "SS210", "copy the object in the struct; return a reference with 'ref readonly'")]
    [InlineData("sealed class D { S _s; ref readonly S R => ref _s; int G() { S x = R; return x.Count; } }", "SS209", "use the value in place")]
    [InlineData("static class D { static void G(int[] a) { S[] z = new S[2]; } }", "SS100", "local 'z'", "'S' is a struct with an object")]
    [InlineData("static class D { static void G() { S? z = null; } }", "SS100", "can be nullable, because 'S' is a struct with an object")]
    public void Messages_name_a_way_out_that_exists(string type, string code, params string[] messages) =>
        AssertError(type + InMain("return 0;"), code, messages);

    [Fact]
    public void A_property_that_is_only_set_is_not_said_to_copy() => AssertError(
        "sealed class K { S _s; public S P { set { _s = value; } } } " + InMain("return 0;"), "SS100", "property 'P' of type 'S' without a get accessor; use a method");

    /// <summary>A method that returns a reference takes nothing away. So 'ref readonly' works where only 'in' is given.</summary>
    [Theory]
    [InlineData("S", "k.R.Count")]
    [InlineData("Node?", "k.R == null ? 1 : 0")]
    public void Returning_a_shared_reference_changes_nothing(string type, string read)
    {
        string mir = Lower($"sealed class K {{ {type} _v; public ref readonly {type} R => ref _v; }} static class D {{ public static int F(in K k) => {read}; }} " + InMain("var k = new K(); return D.F(in k);"));

        Assert.DoesNotContain("take", mir[mir.IndexOf("fn K.get_R", StringComparison.Ordinal)..].Split("\nfn ")[0]);
    }

    private static IEnumerable<int[]> Permutations(int count) => count == 0 ? [[]]
        : Permutations(count - 1).SelectMany(p => Enumerable.Range(0, count).Select(i => (int[])[.. p[..i], count - 1, .. p[i..]]));

    private static string InMain(string body) => $$"""
        static class Program
        {
            static void Use(S s) { } static S Id(S s) => s; static bool Fill(out S s) { s = new S(null, 2); return false; } static int Any<T>(T value) => 1;
            static int Replace(ref S s) { s = default; return 1; } static int ReplaceIn(ref Holder h) { h.F = default; return 1; }
            static int Main() { {{body}} }
        }
        """;

    private static string LowerMain(string body)
    {
        string mir = Lower(InMain(body));
        return mir[mir.IndexOf("fn Program.Main()", StringComparison.Ordinal)..].Split("\nfn ")[0];
    }

    /// <summary>The MIR before its verification, so that a test shows what this stage does.</summary>
    private static string Lower(string source)
    {
        var symbols = Prepare(source + Types, out var sink);
        var methods = RoslynFrontend.LowerMethods(symbols, sink);
        Assert.Empty(sink.ToSorted());
        return Print(symbols, methods);
    }

    private static string Print(ProgramSymbols symbols, IEnumerable<MirMethod> methods)
    {
        var all = methods.ToArray();
        return MirPrinter.Print(new MirProgram(symbols.Classes, [.. all], all.Single(m => m.Name == "Program.Main()").Id)).ReplaceLineEndings("\n");
    }

    private static void AssertError(string source, string code, params string[] messages)
    {
        var diagnostics = RoslynFrontend.Compile("p.cs", source + Types).Diagnostics.Where(d => d.Severity == SafeSharp.IR.DiagnosticSeverity.Error).ToArray();

        Assert.NotEmpty(diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Code.StartsWith("CS", StringComparison.Ordinal) || d.Code == "SS900");
        Assert.Contains(diagnostics, d => d.Code == code && messages.All(m => d.Message.Contains(m, StringComparison.Ordinal)));
    }

    private static ProgramSymbols Prepare(string source, out DiagnosticSink sink)
    {
        var tree = CSharpProgram.Parse(SourceText.From(source), "p.cs");
        var compilation = CSharpProgram.Create(tree);
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
        sink = new DiagnosticSink("p.cs");
        var valid = SubsetValidation.Run(compilation, [tree], sink);
        Assert.Empty(sink.ToSorted());
        return new ProgramSymbols(compilation, valid!.Types, valid.Bodies);
    }
}
