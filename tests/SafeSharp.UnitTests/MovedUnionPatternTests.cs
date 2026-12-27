using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// What the variable of a pattern does with an object, or a struct with one, in a union, see ADR-0030, section 8. In C# it is a copy, so
/// each test of a variable that takes the union apart is one that would run and differ from .NET if it only lent.
/// </summary>
public class MovedUnionPatternTests
{
    private const string Types = """

        interface ICounter { void Up(); int Get(); }
        interface IPure { [System.Diagnostics.Contracts.Pure] int Get(); }
        struct Counter : ICounter, IPure
        {
            public int N; public int Auto { get; set; }
            public void Up() { N++; } public int Get() => N; public int this[int i] { get => N + i; set { N = value; } }
        }
        sealed class Node
        {
            public int N; public Node? Next; public U F;
            public Node(int n) { N = n; F = new Bad(n); }
            public void Up() { N++; }
        }
        struct Good
        {
            public Node? Value; public int Count; public Counter C; public int[]? Items; public int Auto { get; set; }
            public Good(Node? value) { Value = value; }
            public void Direct() { Count++; }
            public void Indirect() { Direct(); }
            public void Inside() { C.Up(); }
            public readonly void OnCopy() { C.Up(); }
            public readonly Counter R; public void OnReadOnlyField() { R.Up(); }
            public Counter Fixed { get; } public void OnReadOnlyProperty() { Fixed.Up(); }
            public void ByReference() { ref int x = ref Count; x = 5; }
            public void ByReferenceOfPart() { ref Counter c = ref C; c.N = 5; }
            public void ByArgument() { Program.Add(ref Count); }
            public void ByConstraint() { Program.UpOf(ref C); }
            public void Whole() { this = new Good(null); }
            public void Object() { if (Value != null) Value.N = 5; }
            public void Element() { Items![0] = 5; }
            public int Read() => Count + C.Get();
            public Node? Lent() => Value;
            public Node? Taken() { Node? old = Value; Value = null; return old; }
            public int Changing { get { Count++; return Count; } }
            public int Settable { get => Count; set { Count = value; } }
            public int OfObject { get => Value!.N; set { Value!.N = value; } }
        }
        struct Bad { public int Code; public Bad(int code) { Code = code; } }
        union U(Good, Bad, Node)
        {
            public Node? Find() { if (this is Good g) return g.Value; if (this is Node n) return n; return null; }
            public void Reset() { this = new Bad(0); }
            public void Change() { if (this is Node n) n.N = 9; }
            public int Code() => this switch { Good g => g.Count, Bad b => b.Code, Node n => n.N };
        }
        sealed class Holder
        {
            public U F; public readonly U K; public U P { get; set; }
            public Holder(U f, U k) { F = f; K = k; P = new Bad(0); }
            public Holder Self() => this;
            public U Fresh() => new Node(3);
            public void Reset() { F = new Bad(1); }
        }
        """;

    // Rule 9: lends or owns

    [Theory]
    [InlineData("W(g.Count);")]
    [InlineData("W(g.Read());")]
    [InlineData("W(g.Value!.N);")]
    [InlineData("W(g.C.Get());")]
    [InlineData("W(g.Settable);")]
    [InlineData("W(g.OfObject);")]
    [InlineData("W(g.C[1]);")]
    [InlineData("if (g.Value == null) W(1);")]
    [InlineData("W(g.Lent()!.N);")]
    [InlineData("ref readonly int x = ref g.Count; W(x);")]
    [InlineData("ref readonly Good x = ref g; W(x.Count);")]
    [InlineData("W(Look(in g));")]
    [InlineData("W(PureOf(in g.C));")]
    public void Lends_a_struct_that_is_only_read(string body) => AssertLends(body, isExclusive: false);

    [Theory]
    [InlineData("g.Value!.N = 5;")]
    [InlineData("g.Value!.N++;")]
    [InlineData("g.Value!.Up();")]
    [InlineData("g.Value!.Next = new Node(1);")]
    [InlineData("g.Items![0] = 5;")]
    [InlineData("g.Object();")]
    [InlineData("g.Element();")]
    [InlineData("g.OfObject = 5;")]
    [InlineData("g.Lent()!.N = 5;")]
    [InlineData("Add(ref g.Value!.N);")]
    public void Lends_a_struct_when_only_its_object_changes(string body) => AssertLends(body, isExclusive: true);

    [Theory]
    [InlineData("g.Count = 5;")]
    [InlineData("g.Count += 5;")]
    [InlineData("g.Count++;")]
    [InlineData("g.Auto = 5;")]
    [InlineData("g.C.N = 5;")]
    [InlineData("g.C.Auto++;")]
    [InlineData("g.C[0] = 5;")]
    [InlineData("g.C.Up();")]
    [InlineData("g.C = default;")]
    [InlineData("g.Items = null;")]
    [InlineData("g.Value = null;")]
    [InlineData("g = new Good(null);")]
    [InlineData("ref int x = ref g.Count; x = 5;")]
    [InlineData("ref Good x = ref g; x.Count = 5;")]
    [InlineData("ref Counter x = ref g.C; x.N = 5;")]
    [InlineData("Add(ref g.Count);")]
    [InlineData("UpOf(ref g.C);")]
    public void Takes_a_struct_that_changes(string body) => AssertTakes(body, "is changed");

    /// <summary>Whether the method of the struct says <c>readonly</c> makes no difference.</summary>
    [Theory]
    [InlineData("g.Direct();")]
    [InlineData("g.Indirect();")]
    [InlineData("g.Inside();")]
    [InlineData("g.ByReference();")]
    [InlineData("g.ByReferenceOfPart();")]
    [InlineData("g.ByArgument();")]
    [InlineData("g.ByConstraint();")]
    [InlineData("g.Whole();")]
    [InlineData("var x = g.Taken();")]
    [InlineData("W(g.Changing);")]
    [InlineData("g.Settable = 5;")]
    [InlineData("g.Settable++;")]
    public void Takes_a_struct_when_a_method_changes_it(string body) => AssertTakes(body, "is changed");

    [Theory]
    [InlineData("Node? x = g.Value;")]
    [InlineData("Good x = g;")]
    [InlineData("Eat(g.Value);")]
    [InlineData("Eat(g.Value!.Next);")]
    [InlineData("if (g.Value != null) u = new U(g.Value);")]
    public void Takes_what_is_given_away(string body) => AssertTakes(body, "is given away");

    [Theory]
    [InlineData("u = new Bad(1); W(g.Count);", true)]
    [InlineData("W(g.Count); u = new Bad(1);", false)]
    [InlineData("W(g.Count); u = new Bad(g.Count);", false)]
    public void Takes_when_the_union_is_replaced_before_a_use(string body, bool isTaken)
    {
        if (isTaken)
        {
            AssertTakes(body, "'u' is assigned", isUsable: true);
        }
        else
        {
            AssertLends(body, isExclusive: false);
        }
    }

    [Theory]
    [InlineData("W(n.N);", "lend shared _1.3!trusted")]
    [InlineData("n.N = 5;", "lend exclusive _1.3!trusted")]
    [InlineData("n.F = new Bad(1);", "lend exclusive _1.3!trusted")]
    [InlineData("if (n.F is Node m) W(m.N);", "lend shared _1.3!trusted")]
    [InlineData("if (n.F is Node m) m.N = 5;", "lend exclusive _1.3!trusted")]
    [InlineData("Eat(n);", null)]
    [InlineData("n = new Node(2);", null)]
    [InlineData("u = n;", null)]
    [InlineData("var x = n.Next;", null)]
    [InlineData("if (n.F is Node m) Eat(m);", null)]
    [InlineData("if (n.F is Good m) m.Count++;", null)]
    [InlineData("ref Node x = ref n; x = new Node(2);", null)]
    public void An_object_is_lent_or_taken(string body, string? lent)
    {
        string mir = LowerMember($"static void M(U u) {{ if (u is Node n) {{ {body} }} }}");

        if (lent is not null)
        {
            Assert.Contains(lent, mir);
            Assert.DoesNotContain("move _1", mir);
        }
        else
        {
            Assert.Contains("= move _1", mir);
            Assert.Contains("= unwrap trusted", mir);
        }
    }

    [Theory]
    [InlineData("Make()")]
    [InlineData("h.Fresh()")]
    [InlineData("(b ? Make() : new U(new Bad(1)))")]
    [InlineData("new U(new Node(1))")]
    public void A_value_without_a_name_is_taken(string tested)
    {
        string mir = LowerMember($"static void M(Holder h, bool b) {{ if ({tested} is Node n) W(n.N); }}");

        Assert.Contains("= unwrap trusted", mir);
        Assert.DoesNotContain("!trusted", mir);
    }

    [Theory]
    [InlineData("static Node? M(U u) { if (u is Node n) return n; return null; }", true)]
    [InlineData("static Node? M(U u) { if (u is Good g) return g.Value; return null; }", true)]
    [InlineData("static Node? M(ref U u) { if (u is Node n) return n; return null; }", false)]
    [InlineData("static Node? M(in U u) { if (u is Good g) return g.Value; return null; }", false)]
    [InlineData("static Node? M(in Holder h) { if (h.Self().F is Node n) return n; return null; }", false)]
    public void The_owner_of_the_union_decides_about_a_result(string member, bool isTaken)
    {
        string mir = LowerMember(member);

        Assert.Equal(isTaken, mir.Contains("= take ", StringComparison.Ordinal));
        Assert.Equal(!isTaken, mir.Contains("borrow shared", StringComparison.Ordinal) || mir.Contains("lend shared", StringComparison.Ordinal));
    }

    [Fact]
    public void An_unknown_method_can_change_the_struct() => AssertError(
        "struct S<T> where T : unmanaged, ICounter { public T V; public Node? O; public void Up() { V.Up(); } public void Get() { int x = V.Get(); } } union V<T>(S<T>, bool) where T : unmanaged, ICounter; "
        + InProgram("static void M<T>(V<T> v) where T : unmanaged, ICounter { if (v is S<T> s) s.Get(); bool b = v is bool; } static void Run() { V<Counter> v = true; M(v); }"), "SS204", "'s' is changed");

    [Fact]
    public void A_pure_method_of_an_interface_does_not_change_the_struct() => Verify(
        "struct S<T> where T : unmanaged, IPure { public T V; public Node? O; public int Get() => V.Get(); } union V<T>(S<T>, bool) where T : unmanaged, IPure; "
        + InProgram("static void M<T>(V<T> v) where T : unmanaged, IPure { if (v is S<T> s) W(s.Get()); bool b = v is bool; } static void Run() { V<Counter> v = true; M(v); }"));

    // Rules 8, 11, 12, 14 to 17: the MIR

    [Theory]
    [InlineData("u is Good or Node")]
    [InlineData("u is not Good")]
    [InlineData("u is Good _")]
    [InlineData("u is Bad b && b.Code > 1")]
    [InlineData("u switch { Good => true, _ => false }")]
    public void A_test_alone_moves_and_lends_nothing(string test)
    {
        string mir = LowerMember($"static bool M(U u) => {test};");

        Assert.DoesNotContain("move _1", mir);
        Assert.DoesNotContain("borrow", mir);
        Assert.DoesNotContain("lend ", mir);
        Verify(InProgram($"static bool M(in U u) => {test};"));
    }

    [Fact]
    public void Takes_the_whole_union_where_the_pattern_matches() => Assert.Contains("""
          bb3:
            _4 = move _1
            drop _5
            _5 = take _4.1
            drop _4
            goto bb1
        """.ReplaceLineEndings("\n"), LowerMember("static void M(U u) { if (u is Good g) g.Count++; }", isRaw: false));

    [Fact]
    public void A_union_that_did_not_match_is_still_there()
    {
        Verify(InProgram("static int M(U u) { if (u is not Node n) return u.Code(); Eat(n); return 0; }"));
        Verify(InProgram("static int M(U u) { if (u is Node n) { Eat(n); return 0; } return u.Code(); }"));
        AssertError(InProgram("static int M(U u) { if (u is Good g && g.Count > 3) { Eat(g.Value); return 0; } return u.Code(); }"), "SS204", "'g.Value' is given away");
    }

    [Theory]
    [InlineData("if (u is Node n && (b ? n.N > 1 : false)) W(n.N);")]
    [InlineData("if (b ? u is Node n && n.N > 1 : false) W(1);")]
    [InlineData("if ((u is Node n ? true : false) && n.N == 1) W(1);")]
    [InlineData("if (!(u is not Node n)) W(n.N);")]
    [InlineData("if (!(u is Node n) || n.N > 5) W(1); else W(n.N);")]
    [InlineData("if (u is not Node n) n = new Node(8); W(n.N); Eat(n);")]
    [InlineData("if (u is not Good g) g = new Good(null); W(g.Count);")]
    [InlineData("while (true) { if (u is Node n) { W(n.N); break; } }")]
    [InlineData("for (int i = 0; u is Node n && i < 3; i++) W(n.N + i);")]
    [InlineData("for (int i = 0; i < 3; i++) { if (u is not Node n) continue; W(n.N); }")]
    [InlineData("while (u is Node n) { if (n.Next == null) u = new Bad(1); else u = n.Next; }")]
    [InlineData("W(u is Node n ? n.N : 3);")]
    [InlineData("bool c = u is Node n && n.N > 0;")]
    public void A_variable_has_a_value_on_every_way(string body) => Verify(InProgram($"static void M(U u, bool b) {{ {body} }}"));

    /// <summary>C# knows that the pattern matched, and MIR does not.</summary>
    [Theory]
    [InlineData("if ((u is Node n) is true) W(n.N);", 'n')]
    [InlineData("if ((u is Node n) is true) Eat(n);", 'n')]
    [InlineData("if ((u is Node n && n.N > 1) is true) W(n.N);", 'n')]
    [InlineData("for (int i = 0; i < 3; i++) { if ((u is Node n) is true) W(n.N); }", 'n')]
    [InlineData("if ((u is Good g) is true) W(g.Count);", 'g')]
    public void A_way_that_MIR_does_not_know_is_rejected(string body, char name) => AssertError(
        InProgram($"static void M(U u) {{ {body} }}"), "SS100", $"the way in which '{name}' gets its value here; declare it in the condition of an 'if' of its own");

    [Fact]
    public void Temporaries_live_as_long_as_the_variable_that_lends()
    {
        string mir = LowerMember("static void M() { if (new Holder(Make(), Make()).Self().F is Node n) { W(n.N); } W(1); }", isRaw: false);

        Assert.True(mir.IndexOf("call Program.W(i32)", StringComparison.Ordinal) < mir.IndexOf("drop _3", StringComparison.Ordinal), mir);
    }

    /// <summary>The place is evaluated once, and its own guard does not keep what the patterns take or lend.</summary>
    [Theory]
    [InlineData("static int Next(ref int i) { i++; return 0; } static void M(Holder?[] a) { int i = 0; if (a[Next(ref i)]!.F is Node n) W(n.N + i); }")]
    [InlineData("static void M(Holder?[] a) { if (a[0]!.F is Node n) { n.N = 5; W(n.N); } }")]
    [InlineData("static void M(Holder h) { if (h.F is Node n) W(n.N); h.Reset(); }")]
    [InlineData("static void M(Holder h) { if (h.P is Good g) W(g.Count); h.P = new Bad(2); }")]
    public void Lends_from_a_place(string member) => Verify(InProgram(member));

    // Rules 13, 18 to 20: from where, members and effects

    [Theory]
    [InlineData("static void M(Holder h) { if (h.F is Node n) { h.F = new Bad(1); Eat(n); } }", null)]
    [InlineData("static void M(ref U u) { if (u is Good g) { u = new Bad(1); Eat(g.Value); } }", null)]
    [InlineData("static void M(Holder h) { if (h.F is Node n) Eat(n); }", null)]
    [InlineData("static void M(ref Holder h) { if (h.F is Node n) Eat(n); }", "SS210")]
    [InlineData("static void M(ref U u) { if (u is Good g) g.Count++; }", "SS210")]
    [InlineData("static void M(in U u) { if (u is Node n) Eat(n); }", "SS209")]
    [InlineData("static void M(in Holder h) { if (h.K is Good g) g.Count++; }", "SS209")]
    [InlineData("static void M(Holder?[] a) { if (a[0]!.F is Node n) Eat(n); }", "SS210")]
    [InlineData("static void M(Holder h) { if (h.Self().F is Node n) Eat(n); }", "SS210")]
    public void Can_be_taken_from_where_a_struct_can(string member, string? code)
    {
        if (code is null)
        {
            Verify(InProgram(member));
        }
        else
        {
            AssertError(InProgram(member), code, "the pattern '", "takes the value out of '");
        }
    }

    [Theory]
    [InlineData("if (u is Node n) { u.Reset(); W(n.N); }", "SS202")]
    [InlineData("if (u is Node n) { Eat(u); W(n.N); }", "SS201")]
    [InlineData("if (u is Node n) { W(n.N + ResetOf(ref u)); W(n.N); }", "SS202")]
    [InlineData("if (u is Node n) { n.N = ResetOf(ref u); }", "SS202")]
    [InlineData("if (u is Good g) { if (u is Good k) { k.Value!.N = 1; W(g.Value!.N); } }", "SS202")]
    [InlineData("if (h.F is Node n) { h.Reset(); W(n.N); }", "SS202")]
    [InlineData("if (h.F is Node n) { h = new Holder(Make(), Make()); W(n.N); }", "SS208")]
    [InlineData("for (int i = 0; i < 2; i++) { if (u is Node n) { for (int k = 0; k < 2; k++) { W(n.N); u = new Bad(1); } } }", "SS208")]
    public void The_union_cannot_change_while_it_is_lent(string body, string code) =>
        AssertError(InProgram($"static void M(U u, Holder h) {{ {body} }}"), code);

    [Theory]
    [InlineData("static void M(in U u) { if (u is Node n) n.N = 1; }")]
    [InlineData("static void M(in U u) { if (u is Good g) g.Value!.N = 1; }")]
    public void An_object_does_not_change_through_a_shared_reference(string member)
    {
        var error = Assert.Single(Errors(InProgram(member)));

        Assert.Equal("SS209", error.Code);
        Assert.Contains("changed through '", error.Message);
    }

    [Theory]
    [InlineData("h.K.Reset();", "SS100", "hidden copy")]
    [InlineData("h.P.Reset();", "SS100", "hidden copy")]
    [InlineData("Eat(h.F.Find());", "SS210", "lent")]
    [InlineData("var x = u.Find(); u.Reset(); W(x!.N);", "SS202", "'u'")]
    public void Members_of_a_union(string body, string code, string message) =>
        AssertError(InProgram($"static void M(U u, Holder h) {{ {body} }}"), code, message);

    [Fact]
    public void A_method_that_changes_an_object_through_its_union_is_exclusive()
    {
        Verify(InProgram("static void M(U u) { u.Change(); W(u.Code()); W(u.Find()!.N); }"));
        AssertError(InProgram("static void M(U u) { if (u is Node n) { u.Change(); W(n.N); } }"), "SS202", "'u'");
    }

    [Fact]
    public void A_switch_moves_only_with_a_variable_that_takes()
    {
        Verify(InProgram("static int M(U u) { switch (u) { case Good g: W(g.Count); break; case Node n: W(n.N); break; default: break; } return u.Code(); }"));
        AssertError(InProgram("static int M(U u) { switch (u) { case Good g: W(g.Count); break; case Node n: Eat(n); break; default: break; } return u.Code(); }"),
            "SS204", "the pattern 'Node n' takes");
        AssertError(InProgram("static U M(U u) => u switch { Node => (U)new Bad(1), _ => new Bad(2) };"), "SS100", "'switch' expression");
    }

    // The messages

    [Theory]
    [InlineData("if (u is Good g) Eat(g.Value); W(u.Code());", "SS204",
        "; a value with an object or array is moved, not copied; the pattern 'Good g' takes the value out of 'u', because 'g.Value' is given away at line 3")]
    [InlineData("if (u is Good g) g.Count++; W(u.Code());", "SS204", "; the pattern 'Good g' takes the value out of 'u', because 'g' is changed at line 3")]
    [InlineData("if (u is Good g) { bool b = g.Value == null; g.Direct(); W(u.Code()); }", "SS200", "; the pattern 'Good g' takes the value out of 'u', because 'g' is changed at line 3")]
    [InlineData("Holder h = new Holder(Make(), Make()); if (h.F is Good g) { h.F = new Bad(1); W(g.Count); Eat(h.F); W(h.F.Code()); }", "SS200", "'h.F' no longer has a value")]
    [InlineData("for (int i = 0; i < 2; i++) { if (u is Good g) { if (i == 5) u = new Bad(1); W(g.Count); } }", "SS204",
        "because 'u' is assigned at line 3 while 'g' is still used")]
    public void Says_why_a_pattern_takes(string body, string code, string message) => AssertError(InProgram($"static void M(U u) {{\n {body} }}", isFirst: true), code, message);

    /// <summary>The addition comes from the place of the move, so each message of the analysis about one needs a test.</summary>
    [Theory]
    [InlineData("static void M(ref U u) { if (u is Good g) g.Count++; }", "SS210", "'u' is moved here, so it must be assigned again before the method returns, on every path; the pattern 'Good g' takes the value out of 'u', because 'g' is changed at line 1")]
    [InlineData("static void M(in U u) { if (u is Good g) g.Count++; }", "SS209", "use 'ref' instead of 'in' or 'ref readonly'; the pattern 'Good g' takes the value out of 'u', because 'g' is changed at line 1")]
    [InlineData("static void M(Holder?[] a) { if (a[0]!.F is Good g) g.Count++; }", "SS210", "puts another union in its place; the pattern 'Good g' takes the value out of 'a[0]!.F', because 'g' is changed at line 1")]
    [InlineData("static void M(Holder h) { if (h.Self().F is Good g) g.Count++; }", "SS210", "; the pattern 'Good g' takes the value out of 'h.Self().F', because 'g' is changed at line 1")]
    [InlineData("static void M(ref Holder h) { if (h.F is Good g) { g.Count++; W(h.F.Code()); h.F = new Bad(1); } }", "SS200", "; the pattern 'Good g' takes the value out of 'h.F', because 'g' is changed at line 1")]
    public void Says_why_a_pattern_takes_in_every_message(string member, string code, string message) => AssertError(InProgram(member), code, message);

    [Theory]
    [InlineData("if (u is Good g) { u.Reset(); W(g.Count); }", "SS202", "the shared loan of 'u.Good' from line 1")]
    [InlineData("if (h.F is Node n) { h.Reset(); W(n.N); }", "SS202", "the shared loan of 'h.F.Node' from line 1")]
    public void Names_a_case_by_its_type(string body, string code, string message) => AssertError(InProgram($"static void M(U u, Holder h) {{ {body} }}"), code, message);

    /// <summary>MIR lets one statement bind a reference, so each condition must become code only once.</summary>
    [Theory]
    [InlineData("do { W(1); } while (u is Node n && n.N > 5);")]
    [InlineData("int c = 0; do { c++; if (c == 2) continue; } while (u is Node n && c < n.N);")]
    [InlineData("for (int i = 0; u is Node n && i < n.N; i++) { if (i == 1) continue; W(i); }")]
    [InlineData("int c = 0; while (b ? u is Node n && c < n.N : false) { c++; if (c == 1) continue; if (c == 2) break; }")]
    [InlineData("if ((u is Node n || u is Good) && (u is Node k || b)) W(1);")]
    [InlineData("if (!(u is Node n && n.N > 1) || b) W(1);")]
    [InlineData("if ((b ? u is Node n : u is Node m) || b) W(1);")]
    [InlineData("if ((u is Node n) == (u is Node m)) W(1);")]
    [InlineData("if (u is not (not Node n)) W(n.N);")]
    [InlineData("switch (u) { case Node n: case Good g: W(1); break; default: W(2); break; }")]
    [InlineData("switch (u) { default: W(2); break; case (Node n): W(n.N); break; }")]
    [InlineData("b &= u is Node n && n.N > 1;")]
    public void Binds_a_variable_once(string body) => Verify(InProgram($"static void M(U u, bool b) {{ {body} }}"));

    /// <summary>It is not part of a method in the source, but of each constructor.</summary>
    [Fact]
    public void A_pattern_can_be_in_an_initializer() => Verify(
        "sealed class K { public bool B = Program.Make() is Node n && n.N > 0; public K() { } public K(int x) { } } " + InProgram("static void M() { }"));

    [Theory]
    [InlineData("int A = new Holder(Program.Make(), Program.Make()).Self().F is Node n ? n.N : 0;")]
    [InlineData("int A = new Holder(Program.Make(), Program.Make()).Self().F switch { Node n => n.N, Good g => g.Count, Bad => 0 };")]
    [InlineData("int A = Program.Out(out U u) && u is Node m && u is Node ? 1 : 0;")]
    [InlineData("int A = Program.Out(out U u) && (u is Node m ? true : false) && m.N > 1 ? 1 : 0;")]
    [InlineData("int A { get; } = Program.Out(out U u) && u is Node m && m.N > u.Code() ? 1 : 0;")]
    public void A_pattern_in_an_initializer_can_lend(string member) => Verify(
        $"sealed class K {{ public {member} }} " + InProgram("public static bool Out(out U u) { u = new Bad(1); return true; }"));

    /// <summary>Only an assignment between a pattern and a use of its variable matters, not one in an earlier section.</summary>
    [Theory]
    [InlineData("static void M(ref U u) { switch (u) { case Node n: u = new Bad(n.N); break; case Good g: W(g.Count); break; } }")]
    [InlineData("static void M(ref U u) { switch (u) { case Good g: W(g.Count); break; case Node n: u = new Bad(n.N); break; } }")]
    public void An_assignment_in_an_earlier_section_does_not_matter(string member)
    {
        Assert.DoesNotContain("= take ", LowerMember(member));
        Verify(InProgram(member));
    }

    [Theory]
    [InlineData("static Node? M(ref U u) => u is Node n ? n : null;", "SS100", "a conditional expression that lends an object; use 'if' with two 'return' statements")]
    [InlineData("static Node? M(in Holder h) => h.F is Good g ? g.Value : null;", "SS100", "a conditional expression that lends an object; use 'if' with two 'return' statements")]
    [InlineData("static Good M(ref U u) { if (u is Good g) return g; return new Good(null); }", "SS210", "return the parts that the caller needs, or assign another union to 'u' before you return it")]
    [InlineData("static Good M(ref U u) => u is Good g ? g : new Good(null);", "SS210", "the pattern 'Good g' takes the value out of 'u', because 'g' is given away")]
    public void Says_how_to_return_what_a_pattern_lends(string member, string code, string message) => AssertError(InProgram(member), code, message);

    [Fact]
    public void The_owner_of_a_union_can_return_a_part_conditionally() => Verify(InProgram("static Node? M(U u) => u is Node n ? n : null;"));

    /// <summary>In C#, each changes a copy of the field.</summary>
    [Theory]
    [InlineData("g.OnCopy();")]
    [InlineData("g.OnReadOnlyField();")]
    [InlineData("g.R.Up();")]
    [InlineData("g.OnReadOnlyProperty();")]
    [InlineData("g.Fixed.Up();")]
    public void What_changes_only_a_copy_does_not_change_the_struct(string body) => AssertLends(body, isExclusive: true);

    [Fact]
    public void Does_not_name_a_pattern_that_only_lends()
    {
        var errors = Errors(InProgram("static void M(U u) { if (u is Good g) W(g.Count); Eat(u); W(u.Code()); }"));

        Assert.Equal("SS200", Assert.Single(errors).Code);
        Assert.DoesNotContain("pattern", errors[0].Message);
    }

    private static void AssertLends(string body, bool isExclusive)
    {
        string member = $"static void M(U u) {{ if (u is Good g) {{ {body} }} W(u.Code()); }}";
        string mir = LowerMember(member);

        Assert.Contains($"= borrow {(isExclusive ? "exclusive" : "shared")} _1.1", mir);
        Assert.DoesNotContain("move _1", mir);
        Verify(InProgram(member));
    }

    private static void AssertTakes(string body, string reason, bool isUsable = false)
    {
        string member = $"static void M(U u) {{ if (u is Good g) {{ {body} }} ";
        string mir = LowerMember(member + "}");

        Assert.Contains("= move _1", mir);
        Assert.DoesNotContain("_1.1", mir);
        Verify(InProgram(member + "}"));
        if (!isUsable && !body.StartsWith("u = ", StringComparison.Ordinal))
        {
            AssertError(InProgram(member + "W(u.Code()); }"), "SS204", "the pattern 'Good g' takes the value out of 'u'", reason);
        }
    }

    private static string InProgram(string member, bool isFirst = false) => $"static class Program {{ {(isFirst ? "\n" : "")}{member}" + """

            public static void Add(ref int x) { x++; } public static void UpOf<T>(ref T x) where T : unmanaged, ICounter { x.Up(); }
            static int PureOf<T>(in T x) where T : unmanaged, IPure => x.Get(); static int Look(in Good g) => g.Count;
            static void W(int x) { } static void Eat(Node? n) { } static void Eat(U u) { } public static U Make() => new Node(1);
            static int ResetOf(ref U u) { u = new Bad(1); return 1; }
            static int Main() => 0;
        }
        """;

    /// <summary>The MIR of a method M, before its verification or, with the places of all drops, after it.</summary>
    private static string LowerMember(string member, bool isRaw = true)
    {
        var result = RoslynFrontend.Compile("p.cs", InProgram(member) + Types);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        string mir = MirPrinter.Print(result.Program!.Program).ReplaceLineEndings("\n");
        string found = mir[mir.IndexOf("fn Program.M(", StringComparison.Ordinal)..].Split("\nfn ")[0];
        return isRaw ? string.Join('\n', found.Split('\n').Where(l => !l.Contains("drop", StringComparison.Ordinal))) : found;
    }

    private static void Verify(string source) => Assert.Empty(Errors(source));

    private static CompilerDiagnostic[] Errors(string source) =>
        [.. RoslynFrontend.Compile("p.cs", source + Types).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    private static void AssertError(string source, string code, params string[] messages)
    {
        var diagnostics = Errors(source);

        Assert.NotEmpty(diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Code.StartsWith("CS", StringComparison.Ordinal) || d.Code == "SS900");
        Assert.Contains(diagnostics, d => d.Code == code && messages.All(m => d.Message.Contains(m, StringComparison.Ordinal)));
    }
}
