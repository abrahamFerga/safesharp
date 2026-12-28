using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Results and options with objects, see ADR-0030, section 9. On .NET, an object stays in the result after <c>Unwrap</c>, so each test of
/// something that is rejected after it is a program that could show the difference.
/// </summary>
public class ResultObjectTests
{
    private const string Types = """

        sealed class Node { public int V; public Node? Next; public Node(int v) { V = v; } public void Inc() { V++; } }
        sealed class Tree { public Node Left; public Tree(Node left) { Left = left; } }
        sealed class Box<T> { public int X; public T? Value; }
        struct Pair { public Node? A; public int K; public string? S; public Pair(Node? a, int k) { A = a; K = k; } public void Bump() { K++; } public int Read() => K; public void Touch() { if (A != null) A.V = 7; } }
        struct Plain { public int K; public string? S; public Plain(int k) { K = k; } public int Bump() { K++; return K; } }
        struct Late { public int At; public Late(int at) { At = at; } }
        union Shape(Node, Late) { public int Get() => this is Node n ? n.V : 0; public void Change() { if (this is Node n) n.V = 9; } }
        union Fault(Plain, Late);
        sealed class Holder
        {
            public Result<Node, int> R; public Option<Node> P { get; set; } public readonly Result<Node, int> K; public Option<Pair> S; public Option<Node> P2 = new None();
            public Holder(int v) { R = new Ok<Node>(new Node(v)); P = new None(); K = new Err<int>(v); S = new None(); }
            public Holder Self() => this;
            public void Reset() { R = new Err<int>(0); }
            public ref Result<Node, int> Changing => ref R;
            public ref readonly Result<Node, int> Reading => ref R;
        }
        """;

    // Types

    /// <summary>C# does not always say whether an inferred type argument can be null.</summary>
    [Theory]
    [InlineData("var b = Wrap(new Node(1)); if (b.All() is Some<List<Node>> z) z.Value.Clear();", null)]
    [InlineData("if (Wrap(new Node(1)).All() is Some<List<Node>> z) z.Value.Clear();", null)]
    [InlineData("Node? n = null; if (Wrap(n).All() is Some<List<Node?>> z) z.Value.Clear();", null)]
    [InlineData("Node? n = null; if (Wrap(n).All() is Some<List<Node>> z) z.Value.Clear();", "the '?' of a type argument cannot change")]
    [InlineData("string? n = null; if (Wrap(n).All() is Some<List<string>> z) z.Value.Clear();", "the '?' of a type argument cannot change")]
    [InlineData("var b = Wrap<Node>(null!);", "null is used where an object is needed")]
    public void An_inferred_type_argument_can_be_an_object(string body, string? message)
    {
        string source = "sealed class Bag<T> { public T Item; public Bag(T item) { Item = item; } public Option<List<T>> All() { return new Some<List<T>>(new List<T>()); } } "
            + InProgram("static Bag<T> Wrap<T>(T item) { return new Bag<T>(item); }", body);
        if (message is null)
        {
            Verify(source);
        }
        else
        {
            AssertError(source, "SS212", message);
        }
    }

    /// <summary>The C# compiler only warns about these.</summary>
    [Theory]
    [InlineData("static void O(out Option<Node?> o) { o = new None(); }", "O(out Option<Node> a);")]
    [InlineData("static void O(out Option<Node> o) { o = new None(); }", "O(out Option<Node?> a);")]
    [InlineData("static void O(out Option<Node?> o) { o = new None(); }", "Option<Node> a; O(out a);")]
    [InlineData("static void O(out Option<Node?> o) { o = new None(); } static void F(out Option<Node> o) { O(out o); }", "")]
    [InlineData("static void O(out Option<Node?> o) { o = new None(); }", "var h = new Holder(1); O(out h.P2);")]
    [InlineData("static void O(out Ok<Node?> o) { o = new Ok<Node?>(null); }", "O(out Ok<Node> a);")]
    [InlineData("static void O(out Result<List<Node?>, int> o) { o = new Err<int>(1); }", "O(out Result<List<Node>, int> a);")]
    [InlineData("static bool O<T>(T t, out Option<List<T>> o) { o = new None(); return true; }", "Node? n = null; O(n, out Option<List<Node>> a);")]
    [InlineData("static void O(out Option<string?> o) { o = new None(); }", "O(out Option<string> a);")]
    [InlineData("static void O(out Option<string?> o) { o = new None(); }", "Option<string> a; O(out a);")]
    public void An_out_argument_keeps_its_type_arguments(string method, string body) => AssertError(
        InProgram(method, body), "SS212", "the '?' of a type argument cannot change");

    [Theory]
    [InlineData("Result<Node, int> x = new Ok<Node>(new Node(1));")]
    [InlineData("Result<int, Node> x = new Err<Node>(new Node(1));")]
    [InlineData("Result<Node?, string> x = new Ok<Node?>(null);")]
    [InlineData("Option<Node?[]> x = new Some<Node?[]>(new Node?[2]);")]
    [InlineData("Option<int[]> x = new Some<int[]>(new int[2]);")]
    [InlineData("Option<List<Node>> x = new Some<List<Node>>(new List<Node>());")]
    [InlineData("Option<Dictionary<string, Node>> x = new None();")]
    [InlineData("Option<Box<int>> x = new Some<Box<int>>(new Box<int>());")]
    [InlineData("Option<Pair> x = new Some<Pair>(new Pair(null, 1));")]
    [InlineData("Option<Shape> x = new Some<Shape>(new Node(1));")]
    [InlineData("Result<Late, Fault> x = new Err<Fault>(new Late(1));")]
    [InlineData("Option<Option<Node>> x = new Some<Option<Node>>(new None());")]
    [InlineData("Result<Result<int, string>, string> x = new Err<string>(\"a\");")]
    public void Supports_the_type(string body) => Verify(InMain(body));

    [Theory]
    [InlineData("Option<FileReader>")]
    [InlineData("Result<int, FileReader>")]
    [InlineData("Option<Locked<int>>")]
    [InlineData("Option<System.IDisposable>")]
    public void Rejects_what_cannot_be_moved_into_a_result(string type) => AssertError(
        $"interface IThing {{ }} {InProgram($"static void M(in {type} x) {{ }}")}", "SS100",
        $"type '{type}'; the value and the error of a result or an option cannot be a file, a socket, a lock or an interface");

    [Theory]
    [InlineData("Option<Ok<Node>>", "'Ok' has an object or array here; it can only be a variable, a parameter or a result")]
    [InlineData("List<Ok<Node>>", "'Ok' has an object or array here")]
    [InlineData("Locked<Some<Node>>", "'Some' has an object or array here")]
    [InlineData("List<Ok<Node>[]>", "'Ok' has an object or array here")]
    [InlineData("Box<Err<Node>>", "'Err' has an object or array here")]
    [InlineData("Option<Ok<string>>", "'SafeSharp.Ok<string>' has no value to start with")]
    [InlineData("Option<KeyValuePair<string, int>>", "has no value to start with")]
    [InlineData("List<Option<Node>>", "'Option' is a union with an object or array", "use a class with a field of type 'Option' here")]
    [InlineData("List<Option<Node>[]>", "'Option' is a union with an object or array")]
    [InlineData("Option<Node>?", "can be nullable")]
    public void Rejects_a_type_with_a_case_or_a_result_in_it(string type, params string[] messages) =>
        AssertError(InProgram($"static void M(in {type} x) {{ }}"), "SS100", messages);

    [Theory]
    [InlineData("static void M<T, E>(in Result<T, E> r) where E : unmanaged { }", "type 'Result<T, E>' for a type parameter that can be an object; give 'T' the constraint 'unmanaged', or write the method for one type")]
    [InlineData("static void M<T, E>(in Result<T, E> r) where T : unmanaged { }", "give 'E' the constraint 'unmanaged'")]
    [InlineData("static void M<T>(in Option<T> r) { }", "type 'Option<T>' for a type parameter that can be an object; give 'T' the constraint 'unmanaged'")]
    [InlineData("static void M<T>() { Ok<T>[]? r = null; }", "give 'T' the constraint 'unmanaged'")]
    public void Rejects_a_type_parameter_that_can_be_an_object(string member, string message) => AssertError(InProgram(member), "SS100", message);

    [Theory]
    [InlineData("static int M<T>(in Option<List<T>> o) => o is Some<List<T>> s ? s.Value.Count : 0;", "Option<List<Node>> a = new None(); M(in a); Option<List<int>> b = new None(); M(in b);")]
    [InlineData("static int M<T>(in Option<Box<T>> o) => o is Some<Box<T>> s ? s.Value.X : 0;", "Option<Box<Node>> a = new None(); M(in a);")]
    [InlineData("static List<T> M<T>(Option<List<T>> o) => o.Unwrap();", "M<Node>(new None()); M<int>(new None());")]
    [InlineData("static T M<T>(Option<T> o) where T : unmanaged => o.Unwrap();", "M<int>(new None());")]
    public void Supports_a_type_parameter_inside_another_type(string member, string body) => Verify(InProgram(member, body));

    // For C#, a union can contain a result with itself, because it has an object there. It has no size here.
    [Theory]
    [InlineData("union U(int, Option<U>);")]
    [InlineData("union U(int, Result<int, U>);")]
    [InlineData("union U(int, Option<W>); union W(int, Result<U, int>);")]
    [InlineData("struct S { public Option<S> O; }")]
    [InlineData("struct S { public Node? N; public Option<S> O; } union U(int, S);")]
    public void A_type_that_contains_itself_is_an_error(string types) => AssertAnyError(types + InProgram($"static void M(in {types.Split(' ')[1].Split('(')[0]} u) {{ }}"));

    [Fact]
    public void A_type_can_contain_a_result_with_itself_in_a_class() =>
        Verify("sealed class L { public Option<L> Next; public L() { Next = new None(); } }" + InMain("var l = new L(); l.Next = new Some<L>(new L());"));

    [Theory]
    [InlineData("int")]
    [InlineData("string")]
    [InlineData("Node")]
    public void Deep_nesting_takes_no_time(string type)
    {
        for (int i = 0; i < 40; i++)
        {
            type = $"Option<{type}>";
        }

        Assert.DoesNotContain(Errors(InMain($"{type} x = new None(); System.Console.WriteLine(x.IsSome);")), d => d.Code is not "SS103");
    }

    // Null and zero

    [Theory]
    [InlineData("var o = new Ok<Node>(null);")]
    [InlineData("var o = new Ok<Node>(null!);")]
    [InlineData("Node? n = null; var o = new Ok<Node>(n);")]
    [InlineData("Node? n = null; var o = new Ok<Node>(n!);")]
    [InlineData("var o = new Ok<Node?>(null); Node n = o.Value;")]
    [InlineData("Result<Node?, int> r = new Ok<Node?>(null); Result<Node, int> s = r!;")]
    [InlineData("Result<Node?, int> r = new Ok<Node?>(null); if (r is Ok<Node> o) { }")]
    [InlineData("Result<Node?, int> r = new Ok<Node?>(null); Node n = r.Unwrap();")]
    public void Null_never_gets_in(string body) => AssertError(InMain(body), "SS212");

    [Theory]
    [InlineData("Ok<Node> o = default;", "the default value of type 'SafeSharp.Ok<Node>'; give it a value")]
    [InlineData("var o = default(Some<Node>);", "the default value of type 'SafeSharp.Some<Node>'; give it a value")]
    [InlineData("var o = new Ok<Node>();", "this form of creating 'SafeSharp.Ok<Node>'; give it a value")]
    [InlineData("Ok<Node> o = new();", "this form of creating 'SafeSharp.Ok<Node>'; give it a value")]
    [InlineData("Ok<Pair> o = default;", "the default value of type 'SafeSharp.Ok<Pair>'; give it a value")]
    [InlineData("var o = new Ok<Shape>();", "'SafeSharp.Ok<Shape>'")]
    [InlineData("Result<Node, int> r = default;", "the default value of type 'SafeSharp.Result<Node, int>'; give it a value of one of its case types")]
    [InlineData("Result<Node, int> q = new Err<int>(1); var r = (Result<Node, int>)q;", "a cast to the type that the value already has; remove it")]
    [InlineData("var r = new Result<Node, int>();", "an empty union")]
    [InlineData("Late();", "the default value of")]
    public void Zero_is_never_visible(string body, string message) =>
        AssertError(InProgram("static void Late(Ok<Node> o = default) { }", body), "SS100", message);

    [Theory]
    [InlineData("sealed class K { public Ok<Node> O; }")]
    [InlineData("sealed class K { public Ok<Node> O { get; set; } }")]
    [InlineData("sealed class K { readonly Some<Pair> _o; }")]
    [InlineData("struct K { public Ok<Node> O; }")]
    [InlineData("struct K { public Result<Node, int> O; }")]
    [InlineData("struct K { public Option<int[]> O { get; set; } }")]
    [InlineData("union K(Ok<Node>, Late);")]
    public void Cannot_be_a_part_of(string type) => AssertError(type + InMain(""), "SS100");

    [Fact]
    public void A_field_needs_a_value_in_the_constructor()
    {
        AssertError("sealed class K { public Result<Node, int> R; public K() { } }" + InMain("new K();"), "SS211");
        AssertError("sealed class K { public Option<Node> R { get; set; } }" + InMain("new K();"), "SS211");
    }

    // The content

    /// <summary>The place of the field and never a call of the getter, which would lend the object from a copy.</summary>
    [Theory]
    [InlineData("static int M(Ok<Node> o) { return o.Value.V; }")]
    [InlineData("static void M(Ok<Node> o) { o.Value.V = 1; }")]
    [InlineData("static void M(Ok<Node> o) { o.Value.Inc(); }")]
    [InlineData("static void M(ref Ok<Node> o) { o.Value.V++; }")]
    [InlineData("static Node M(Ok<Node> o) { return o.Value; }")]
    [InlineData("static int M(Ok<Pair> o) { return o.Value.Read(); }")]
    [InlineData("static int M(Ok<int[]> o) { return o.Value[0] + o.Value.Length; }")]
    [InlineData("static int M(Ok<Shape> o) { return o.Value is Node n ? n.V : 0; }")]
    [InlineData("static int M(Result<Node, int> r) { return r is Ok<Node> o ? o.Value.V : r is Err<int> e ? e.Error : 0; }")]
    [InlineData("static int M(Err<Node> e) { return e.Error.V; }")]
    public void The_content_is_a_place(string member)
    {
        string mir = MemberOf(member);

        Assert.DoesNotContain(Lines(mir), l => l.Contains(".get_Value()", StringComparison.Ordinal) || (l.Contains(".get_Error()", StringComparison.Ordinal) && !l.Contains("Err<int>", StringComparison.Ordinal)));
        Verify(InProgram(member));
    }

    [Theory]
    [InlineData("static int M(Ok<int> o) { return o.Value; }", "SafeSharp.Ok<int>.get_Value()")]
    [InlineData("static string M(Err<string> o) { return o.Error; }", "SafeSharp.Err<string>.get_Error()")]
    [InlineData("static int M(Ok<Plain> o) { return o.Value.K; }", "get_Value()")]
    public void A_value_is_still_read_by_the_getter(string member, string call) => Assert.Contains(call, MemberOf(member));

    [Fact]
    public void A_content_without_a_question_mark_has_a_trusted_check()
    {
        Assert.Contains("_1.0!trusted.0", MemberOf("static int M(Ok<Node> o) { return o.Value.V; }"));
        Assert.DoesNotContain("trusted", MemberOf("static int M(Ok<Node?> o) { return o.Value == null ? 1 : 0; }"));
    }

    [Theory]
    [InlineData("Ok<Node> o = new Ok<Node>(new Node(1)); var n = o.Value; n.V = 2; Eat(n);")]
    [InlineData("var o = new Ok<Node?>(new Node(1)); var n = o.Value; if (n != null) n.V = 2;")]
    [InlineData("var o = new Ok<Pair>(new Pair(new Node(1), 2)); Pair p = o.Value; p.Bump();")]
    [InlineData("var o = new Ok<Shape>(new Node(1)); Shape s = o.Value; s.Change();")]
    [InlineData("var l = new List<Node>(); var o = new Ok<Node>(new Node(1)); l.Add(o.Value);")]
    [InlineData("var o = new Ok<Node>(new Node(1)); var p = new Ok<Tree>(new Tree(o.Value));")]
    [InlineData("var o = new Ok<Node>(new Node(1)); o = new Ok<Node>(new Node(2)); W(o.Value.V);")]
    [InlineData("Result<Node, int> r = Make(1); if (r is Ok<Node> o) { Eat(o.Value); }")]
    [InlineData("Result<Node, int> r = Make(1); if (r is Ok<Node> o) { o.Value.V = 3; } if (r is Ok<Node> p) { W(p.Value.V); }")]
    [InlineData("Result<Node, int> r = Make(1); if (r is Ok<Node> o) { r = Make(2); W(o.Value.V); W(r.IsOk); }")]
    [InlineData("Result<Node, int> r = Make(1); if (r is Ok<Node> o) { o = new Ok<Node>(new Node(2)); W(o.Value.V); }")]
    [InlineData("Option<Shape> r = new Some<Shape>(new Node(1)); if (r is Some<Shape> s) { if (s.Value is Node n) n.V = 9; W(s.Value.Get()); } W(r.IsSome);")]
    [InlineData("Option<Option<Node>> r = new Some<Option<Node>>(new Some<Node>(new Node(1))); if (r is Some<Option<Node>> s) { if (s.Value is Some<Node> t) t.Value.V = 3; } W(r.Unwrap().Unwrap().V);")]
    [InlineData("var o = new Ok<Pair>(new Pair(new Node(1), 2)); o.Value.A!.V = 7; W(o.Value.Read()); W(o.Value.A!.V);")]
    [InlineData("var o = new Ok<Plain>(new Plain(1)); W(o.Value.Bump()); W(o.Value.K);")]
    [InlineData("W(MakeOk().Value.V); Eat(MakeOk().Value);")]
    public void Accepts_the_content(string body) => Verify(InMain(body));

    [Theory]
    [InlineData("var o = new Ok<Node>(new Node(1)); Node n = o.Value; W(o.Value.V);", "SS200", "'o.Value' no longer owns an object")]
    [InlineData("var o = new Ok<Node>(new Node(1)); Node n = o.Value; var p = o;", "SS200", "'o.Value' was moved")]
    [InlineData("var o = new Ok<Node>(new Node(1)); var p = o; W(o.Value.V);", "SS200", "'o'")]
    [InlineData("var r = Make(1); if (r is Ok<Node> o) { Eat(o.Value); } W(r.IsOk);", "SS204", "the pattern 'Ok<Node> o' takes the value out of 'r'")]
    [InlineData("var r = Make(1); if (r is Ok<Node> o) { o = new Ok<Node>(new Node(2)); } W(r.IsOk);", "SS204", "the pattern 'Ok<Node> o' takes the value out of 'r'")]
    [InlineData("var o = new Ok<Pair>(new Pair(new Node(1), 2)); o.Value.Bump();", "SS100", "C# calls it on a hidden copy")]
    [InlineData("var o = new Ok<Pair>(new Pair(new Node(1), 2)); o.Value.Touch();", "SS100", "C# calls it on a hidden copy")]
    [InlineData("var o = new Ok<Shape>(new Node(1)); o.Value.Change();", "SS100", "C# calls it on a hidden copy")]
    [InlineData("var l = new Ok<List<int>>(new List<int>()); foreach (int i in l.Value) { l.Value.Add(i); }", "SS202", "")]
    public void Rejects_the_content(string body, string code, string message) => AssertError(InMain(body), code, message);

    // A method that lends an object of its caller cannot take it out of the case, which would leave the caller without one.
    [Theory]
    [InlineData("static Node M(ref Ok<Node> o) { Node n = o.Value; return n; }", "SS210")]
    [InlineData("static void M(ref Ok<Node> o) { Eat(o.Value); }", "SS210")]
    [InlineData("static void M(in Ok<Node> o) { Eat(o.Value); }", "SS209")]
    [InlineData("static void M(ref Ok<Pair> o) { Pair p = o.Value; }", "SS210")]
    [InlineData("static void M(in Ok<Pair> o) { Pair p = o.Value; }", "SS209")]
    public void Cannot_take_the_content_of_the_caller(string member, string code) => AssertError(InProgram(member), code, "'o");

    [Theory]
    [InlineData("static Node M(Ok<Node> o) => o.Value;", "-> Own<Node>")]
    [InlineData("static Node M(Result<Node, int> r) { if (r is Ok<Node> o) return o.Value; return new Node(1); }", "-> Own<Node>")]
    [InlineData("static Node M(ref Ok<Node> o) => o.Value;", "-> lent ")]
    [InlineData("static Node M(in Ok<Node> o) => o.Value;", "-> lent in")]
    [InlineData("static Node? M(in Holder h) { if (h.R is Ok<Node> o) return o.Value; return null; }", "-> lent in")]
    [InlineData("static ref int M(ref Ok<Node> o) => ref o.Value.V;", "-> ref")]
    public void A_returned_content_is_given_away_or_lent(string member, string result)
    {
        string signature = Lines(MemberOf(member))[0];
        Assert.Contains(result, signature);
        Verify(InProgram(member));
    }

    [Theory]
    [InlineData("var o = MakeOk(); Node n = Look(in o); Change(ref o); W(n.V);", "SS202")]
    [InlineData("var o = MakeOk(); Node n = Look(in o); o = MakeOk(); W(n.V);", "SS208")]
    public void A_lent_content_keeps_the_case(string body, string code) =>
        AssertError(InProgram("static Node Look(in Ok<Node> o) => o.Value; static void Change(ref Ok<Node> o) { o = MakeOk(); }", body), code, "'o'");

    // Assigning the case or the result through a reference could replace an object that the call still uses.
    [Theory]
    [InlineData("static int Set(ref Ok<Node> o) { o = MakeOk(); return 1; }", "var o = MakeOk(); W(Add(o.Value, Set(ref o)));")]
    [InlineData("static int Set(ref Result<Node, int> r) { r = Make(2); return 1; }", "var r = Make(1); if (r is Ok<Node> o) W(Add(o.Value, Set(ref r)));")]
    [InlineData("static int Set(ref Option<Pair> r) { r = new None(); return 1; }", "Option<Pair> r = new Some<Pair>(new Pair(new Node(1), 1)); if (r is Some<Pair> o) W(Add(o.Value.A!, Set(ref r)));")]
    public void An_argument_cannot_replace_the_object_of_an_earlier_one(string member, string body) => AssertAnyError(
        InProgram(member + " static int Add(Node n, int k) => n.V + k;", body));

    [Theory]
    [InlineData("static void M(ref Node n, ref Ok<Node> o) { o = MakeOk(); n.V = 1; }", "var o = MakeOk(); M(ref Of(ref o), ref o);")]
    public void The_case_and_its_object_are_not_two_references(string member, string body) => AssertAnyError(InProgram(member + " static ref Node Of(ref Ok<Node> o) => throw null!;", body));

    // Unwrap

    [Theory]
    [InlineData("static Node M(Result<Node, string> r) => r.Unwrap();", "UnwrapOfResult<Node,string>(Val<SafeSharp.Result<Node,string>>)[move _1]")]
    [InlineData("static Node M(Result<int, Node> r) => r.UnwrapErr();", "UnwrapErrOfResult<int,Node>(")]
    [InlineData("static Node M(Option<Node> r) => r.Unwrap();", "UnwrapOfOption<Node>(")]
    [InlineData("static Pair M(Option<Pair> r) => r.Unwrap();", "UnwrapOfOption<Pair>(")]
    [InlineData("static Option<Node> M(Option<Option<Node>> r) => r.Unwrap();", "UnwrapOfOption<SafeSharp.Option<Node>>(")]
    [InlineData("static Node? M(Option<Node?> r) => r.Unwrap();", "UnwrapOfOption<Node?>(")]
    public void Unwrap_takes_the_whole_result_if_the_content_moves(string member, string call)
    {
        string mir = MemberOf(member).Replace(" ", "", StringComparison.Ordinal);
        Assert.Contains("Contents." + call.Split('[')[0].Replace(" ", "", StringComparison.Ordinal), mir);
        Assert.Contains("[move_", mir);
        Verify(InProgram(member));
    }

    [Theory]
    [InlineData("static string M(in Result<Node, string> r) => r.UnwrapErr() + r.UnwrapErr();")]
    [InlineData("static int M(in Result<int, Node> r) => r.Unwrap() + r.Unwrap();")]
    [InlineData("static int M(in Result<int, string> r) => r.Unwrap() + r.Unwrap();")]
    [InlineData("static Late M(in Option<Late> r) => r.Unwrap();")]
    [InlineData("static Fault M(in Option<Fault> r) => r.Unwrap();")]
    public void Unwrap_only_reads_a_value(string member)
    {
        Assert.DoesNotContain("Contents", MemberOf(member));
        Verify(InProgram(member));
    }

    [Theory]
    [InlineData("var r = Make(1); Node n = r.Unwrap(); r = Make(2); W(n.V); W(r.IsOk);")]
    [InlineData("var r = Make(1); if (r.IsErr) return 1; W(r.Unwrap().V);")]
    [InlineData("var r = Make(1); W(r.IsOk && r.Unwrap().V == 3);")]
    [InlineData("var r = Make(1); r.Unwrap();")]
    [InlineData("var r = Make(1); _ = r.Unwrap();")]
    [InlineData("var r = Make(1); r.Unwrap().V = 7;")]
    [InlineData("W(Make(1).Unwrap().V); Eat(Make(2).Unwrap()); W(new Holder(3).R.Unwrap().V);")]
    [InlineData("var h = new Holder(1); Node n = h.R.Unwrap(); h.R = Make(2); h.Reset(); W(n.V);")]
    [InlineData("var h = new Holder(1); Node n = h.K.Unwrap(); W(n.V);")]
    [InlineData("var r = Make(1); ref Result<Node, int> q = ref r; Node n = q.Unwrap(); q = Make(2); W(n.V + r.Unwrap().V);")]
    [InlineData("Option<Option<Node>> r = new None(); if (r is Some<Option<Node>> s) W(s.Value.Unwrap().V);")]
    [InlineData("bool b = true; Node? n = b ? Make(1).Unwrap() : null;")]
    [InlineData("var r = Make(1); while (r.IsOk) { W(r.Unwrap().V); r = new Err<int>(1); }")]
    [InlineData("var r = Make(1); W(r.UnwrapErr()); W(r.UnwrapErr()); W(r.Unwrap().V);")]
    public void Accepts_unwrap(string body) => Verify(InMain(body));

    private const string Taken = "; 'Unwrap()' takes the whole result, 'is Ok<Node> x' only looks at it";

    [Theory]
    [InlineData("var r = Make(1); Node n = r.Unwrap(); W(r.IsOk);", "SS200", Taken)]
    [InlineData("var r = Make(1); Node n = r.Unwrap(); Node m = r.Unwrap();", "SS200", Taken)]
    [InlineData("var r = Make(1); r.Unwrap().V = 7; W(r.Unwrap().V);", "SS200", Taken)]
    [InlineData("var r = Make(1); r.Unwrap(); W(r.UnwrapErr());", "SS200", Taken)]
    [InlineData("var r = Make(1); r.Unwrap(); if (r is Ok<Node> o) W(o.Value.V);", "SS200", Taken)]
    [InlineData("var r = Make(1); r.Unwrap(); var s = r;", "SS200", Taken)]
    [InlineData("var r = Make(1); r.Unwrap().V = r.IsOk ? 1 : 2;", "SS200", Taken)]
    [InlineData("var r = Make(1); W(r.IsOk && r.Unwrap().V == 3 || r.IsErr);", "SS204", Taken)]
    [InlineData("var r = Make(1); bool b = r.IsOk; if (b) Eat(r.Unwrap()); W(r.IsErr);", "SS204", Taken)]
    [InlineData("var r = Make(1); for (int i = 0; i < 2; i++) W(r.Unwrap().V);", "SS204", Taken)]
    [InlineData("Option<Node> o = new None(); Eat(o.Unwrap()); W(o.IsNone);", "SS200", "; 'Unwrap()' takes the whole option, 'is Some<Node> x' only looks at it")]
    [InlineData("Result<int, Node> r = new Err<Node>(new Node(1)); Eat(r.UnwrapErr()); W(r.Unwrap());", "SS200", "; 'UnwrapErr()' takes the whole result, 'is Err<Node> x' only looks at it")]
    [InlineData("Option<Pair> o = new None(); Pair p = o.Unwrap(); W(o.IsNone);", "SS200", "'is Some<Pair> x' only looks at it")]
    [InlineData("var h = new Holder(1); Node n = h.R.Unwrap(); W(h.R.IsOk); h.Reset();", "SS200", Taken)]
    [InlineData("var h = new Holder(1); Node n = h.K.Unwrap(); W(h.K.IsOk);", "SS200", Taken)]
    [InlineData("var h = new Holder(1); Node n = h.R.Unwrap(); h.Reset();", "SS200", Taken)]
    [InlineData("var h = new Holder(1); Node n = h.Self().R.Unwrap();", "SS210", Taken)]
    [InlineData("var h = new Holder(1); Node n = h.Reading.Unwrap();", "SS209", Taken)]
    public void Rejects_what_could_see_that_dotnet_keeps_the_object(string body, string code, string message) => AssertError(InMain(body), code, message);

    [Theory]
    [InlineData("static Node M(in Result<Node, int> r) => r.Unwrap();", "SS209")]
    [InlineData("static int M(in Result<Node, int> r) => r.Unwrap().V;", "SS209")]
    [InlineData("static int M(in Result<Node, int> r) { ref readonly Result<Node, int> q = ref r; return q.Unwrap().V; }", "SS209")]
    [InlineData("static Node M(ref Result<Node, int> r) => r.Unwrap();", "SS210")]
    [InlineData("static int M(ref Result<Node, int> r, bool b) { Node n = r.Unwrap(); if (b) r = Make(2); return n.V; }", "SS210")]
    [InlineData("static Node M(ref Holder h) => h.R.Unwrap();", "SS210")]
    [InlineData("static Node M(in Holder h) => h.R.Unwrap();", "SS209")]
    public void Unwrap_cannot_empty_the_place_of_the_caller(string member, string code) => AssertError(InProgram(member), code, Taken);

    [Theory]
    [InlineData("static Node M(ref Result<Node, int> r) { Node n = r.Unwrap(); r = Make(2); return n; }")]
    [InlineData("static Node M(ref Option<Node> r) { Node n = r.Unwrap(); r = new None(); return n; }")]
    [InlineData("static int M(in Result<Node, int> r) => r is Ok<Node> o ? o.Value.V : r.UnwrapErr();")]
    public void Unwrap_can_replace_the_result_of_the_caller(string member) => Verify(InProgram(member));

    [Theory]
    [InlineData("static int Two(int a, int b) => a + b; static int Reset(ref Result<Node, int> r) { r = Make(5); return 1; }", "var r = Make(1); W(Two(r.Unwrap().V, r.IsOk ? 1 : 0));")]
    [InlineData("static int Two(int a, int b) => a + b; static int Reset(ref Result<Node, int> r) { r = Make(5); return 1; }", "var r = Make(1); r.Unwrap().V = Reset(ref r);")]
    public void The_receiver_is_moved_before_what_follows(string member, string body) => AssertError(InProgram(member, body), "SS200", "'r'");

    [Fact]
    public void A_method_that_unwraps_its_parameter_takes_it()
    {
        Assert.Contains("(Val<SafeSharp.Result<Node, int>>)", MemberOf("static int M(Result<Node, int> r) { return r.Unwrap().V; }"));
        AssertError(InProgram("static int M(Result<Node, int> r) { return r.Unwrap().V; }", "var r = Make(1); M(r); W(r.IsOk);"), "SS200", "'r'");
    }

    // Conversions

    [Theory]
    [InlineData("static Result<Node, int> M(bool b, Node n) { return b ? new Ok<Node>(n) : new Err<int>(2); }")]
    [InlineData("static Result<Tree, int> M(Result<Node, int> r) { if (r is Err<int> e) return e; return new Ok<Tree>(new Tree(r.Unwrap())); }")]
    [InlineData("static Result<Node, int> M(Result<Node, int> r) { if (r is Ok<Node> ok) { ok.Value.V++; return ok; } return new Err<int>(1); }")]
    [InlineData("static Result<Node, int> M(Result<Node, int> r) { if (r.IsErr) return r; return Make(2); }")]
    [InlineData("static Result<Node, int> M(Ok<Node> o) => new Result<Node, int>(o);")]
    [InlineData("static Result<Node, int> M(Ok<Node> o) => (Result<Node, int>)o;")]
    [InlineData("static void M(out Result<Node, int> r) { r = Make(1); }")]
    [InlineData("static void M(out Ok<Node> r) { r = MakeOk(); }")]
    public void Converts(string member) => Verify(InProgram(member));

    [Fact]
    public void A_case_is_moved_into_the_result() =>
        AssertError(InMain("var o = MakeOk(); Result<Node, int> r = o; W(o.Value.V);"), "SS200", "'o'");

    /// <summary>The frontend decides by the type arguments whether something moves, and the verifier finds it in the fields. They must agree.</summary>
    [Fact]
    public void The_symbols_know_what_moves()
    {
        string mir = Lower(InMain("Result<Node, string> a = new Err<string>(\"\"); Result<int, string> b = new Ok<int>(1); W(a.UnwrapErr()); W(b.IsOk);"));

        Assert.Contains("Own<Node>? Value", mir);
        Assert.DoesNotContain("Own<string>", mir);
    }

    private static string InMain(string body) => InProgram("", body);

    private static string InProgram(string member, string body = "") => $$"""

        static class Program
        {
            {{member}}
            public static Result<Node, int> Make(int v) { if (v < 0) return new Err<int>(v); return new Ok<Node>(new Node(v)); }
            public static Ok<Node> MakeOk() => new Ok<Node>(new Node(1));
            static void W(int v) { } static void W(bool v) { } static void W(string v) { } static void Eat(Node? n) { Node? kept = n; }
            static int Main() { {{body}} return 0; }
        }
        """;

    private static string Lower(string source)
    {
        var result = Compile(source);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return MirPrinter.Print(result.Program!.Program).ReplaceLineEndings("\n");
    }

    /// <summary>The MIR of a method M.</summary>
    private static string MemberOf(string member)
    {
        string mir = Lower(InProgram(member));
        return mir[mir.IndexOf("fn Program.M(", StringComparison.Ordinal)..].Split("\nfn ")[0];
    }

    private static string[] Lines(string text) => text.Split('\n');

    private static FrontendResult Compile(string source) =>
        RoslynFrontend.Compile("p.cs", "using SafeSharp; using System.Collections.Generic;" + source + Types);

    private static void Verify(string source) => Assert.Empty(Errors(source));

    private static CompilerDiagnostic[] Errors(string source) => [.. Compile(source).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    private static void AssertError(string source, string code, params string[] messages)
    {
        var diagnostics = Errors(source);

        AssertAnyError(diagnostics);
        Assert.Contains(diagnostics, d => d.Code == code && messages.All(m => d.Message.Contains(m, StringComparison.Ordinal)));
    }

    private static void AssertAnyError(string source) => AssertAnyError(Errors(source));

    private static void AssertAnyError(CompilerDiagnostic[] diagnostics)
    {
        Assert.NotEmpty(diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Code.StartsWith("CS", StringComparison.Ordinal) || d.Code == "SS900");
    }
}
