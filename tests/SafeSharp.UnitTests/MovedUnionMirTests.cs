using System.Collections.Immutable;
using System.Text.RegularExpressions;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// The verifier and the analyses on unions with objects, as specified in ADR-0030, section 8. In MIR, such a union is a struct with a
/// tag and a field for each case, so nothing here needs a rule of its own. The programs are in the notation of <see cref="MirPrinter"/>.
/// </summary>
public class MovedUnionMirTests
{
    private static readonly ImmutableArray<MirClass> Classes = MirText.Classes("""
        class Node { V: i32, Next: Node?, Link: R }
        struct Good { Value: Node?, Count: i32, Name: str? }
        struct Bad { Code: i32, Text: str? }
        struct R { tag: i32, case1: Good, case2: Bad, case3: Node? }
        """);

    /// <summary>What the tests call.</summary>
    private const string Library = """
        fn Eat(r: R) -> void
          storage_dead _1
          return
        fn EatNode(n: Node) -> void
          storage_dead _1
          return
        fn Change(r: ref R) -> void
          storage_dead _1
          return
        fn ChangeNode(n: lent ref Node) -> void
          storage_dead _1
          return
        fn Look(r: in R) -> i32
          _0 = copy *_1.0
          storage_dead _1
          return
        fn Main() -> i32
          _0 = const 0
          return
        """;

    // The ways of part C of the contract in which a pattern gives its variable a value. 'g' is a struct, 'n' a class.
    private const string OwnGood = "_7 = move _1; _6 = take _7.1; storage_dead _7";
    private const string OwnNode = "_7 = move _1; _9 = take _7.3; _8 = unwrap trusted _9; storage_dead _9; storage_dead _7";
    private const string OwnGoodOfOther = "_7 = take *_2; _6 = take _7.1; storage_dead _7";
    private const string OwnNodeOfOther = "_7 = take *_2; _9 = take _7.3; _8 = unwrap trusted _9; storage_dead _9; storage_dead _7";
    private const string LendGood = "_10 = borrow shared _1.1";
    private const string ChangeGood = "_11 = borrow exclusive _1.1";
    private const string LendNode = "_12 = lend shared _1.3!trusted";
    private const string ChangeNode = "_13 = lend exclusive _1.3!trusted";

    /// <summary>
    /// A method that tests a union, and gives the variable of a pattern a value where the case fits. The first of the statements there is
    /// in line 4.
    /// </summary>
    /// <param name="matched">What happens where the case fits.</param>
    /// <param name="after">What happens on both ways afterwards.</param>
    /// <param name="other">What happens where another case is there.</param>
    private static string Pattern(string matched, string after = "", string other = "", string tested = "_1") => $"""
        fn F(r: R, other: ref R, seen: in R, c: bool) -> i32
          _5: bool
          _6: Good g
          _7: R
          _8: Node n
          _9: Node?
          _10: in Good g
          _11: ref Good g
          _12: lent in Node n
          _13: lent ref Node n
          _14: i32 k
          _15: R second
          _16: Good good
          _17: Node? node
          _18: str? text
          _19: ref R
          _20: in R
          _21: hold
          _22: Node
          _23: in Good later
          _24: lent in Node last
          _6 = zero Good
          _5 = Equal(copy {tested}.0, const 1)
          branch copy _5 ? bb1 : bb2
        bb1:
          {Lines(matched)}
          goto bb3
        bb2:
          {Lines(other)}
          goto bb3
        bb3:
          {Lines(after)}
          _0 = const 0
          storage_dead _18
          storage_dead _17
          storage_dead _16
          storage_dead _15
          storage_dead _8
          storage_dead _6
          storage_dead _3
          storage_dead _2
          storage_dead _1
          return
        """;

    private static string Lines(string statements) => statements.Replace("; ", "\n  ", StringComparison.Ordinal);

    private static MirProgram Parse(string source) => MirText.Parse(Classes, $"{source}\n{Library}");

    /// <summary>
    /// What the analyses find. The verifier shares no code with them, so it must accept what all of them accept, and refuse what only the
    /// one for loans refuses.
    /// </summary>
    private static string[] Diagnose(string source)
    {
        var program = ReferenceLiveness.Run(Parse(source));
        Assert.Empty(MirVerifier.CheckLowered(program));
        var ownership = OwnershipAnalysis.Run(program);
        var loans = BorrowAnalysis.Run(program);
        if (ownership.Program is { } elaborated)
        {
            bool isValid = MirVerifier.TryVerify(elaborated, out _, out var errors);
            Assert.True(isValid == loans.IsEmpty, string.Join('\n', errors));
        }

        var found = ownership.Diagnostics.AddRange(loans);
        return [.. (found.IsEmpty ? NullAnalysis.Run(program) : found).Select(d => $"{d.Code} {d.Span!.StartLine}: {d.Message}")];
    }

    /// <summary>The blocks of the method after elaboration.</summary>
    private static string Elaborate(string source)
    {
        Assert.Empty(Diagnose(source));
        string method = MirPrinter.Print(OwnershipAnalysis.Run(ReferenceLiveness.Run(Parse(source))).Program!).ReplaceLineEndings("\n").Split("fn ")[1];
        return Regex.Replace(method[method.IndexOf("  bb0:", StringComparison.Ordinal)..].TrimEnd(), "^  ", "", RegexOptions.Multiline);
    }

    /// <summary>The frontend needs the place of a move to say why a pattern takes the value out of a union.</summary>
    [Theory]
    [InlineData("_8 = move _1; _4 = copy _1.0", "SS200", 2)]
    [InlineData("_5 = take _1.3; _8 = move _1", "SS200", 2)]
    [InlineData("_5 = take _1.3; _5 = take _1.3", "SS200", 2)]
    [InlineData("_5 = take *_2.3", "SS210", 2)]
    [InlineData("_8 = take *_2", "SS210", 2)]
    [InlineData("branch copy _6 ? bb1 : bb2; _8 = move _1; goto bb2; _4 = copy _1.0", "SS204", 3)]
    [InlineData("branch copy _6 ? bb1 : bb2; _5 = take _1.3; goto bb2; _8 = move _1", "SS204", 3)]
    [InlineData("_8 = move _7", "SS211", null)]
    public void Diagnostics_tell_where_the_value_was_moved(string statements, string code, int? line)
    {
        var program = MirText.Parse(Classes, $"""
            fn F(r: R, other: ref R, c: bool) -> void
              _4: i32 n
              _5: Node? node
              _6: bool d
              _7: R none
              _8: R s
              _6 = copy _3
              {string.Join("\n  ", statements.Split("; "))}
              storage_dead _2
              return
            """);

        var found = Assert.Single(OwnershipAnalysis.Run(program).Diagnostics);

        Assert.Equal((code, line), (found.Code, found.MovedAt?.StartLine));
        if (found.MovedAt is { } moved)
        {
            Assert.Contains(code == "SS210" ? "is moved here" : $"moved at line {moved.StartLine}, column {moved.StartColumn}", found.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>The union leaves as a whole, and what is left of it after the case was taken is dropped there.</summary>
    [Theory]
    [InlineData(OwnGood, "_7 = move _1|_6 = take _7.1|drop _7")]
    [InlineData(OwnNode, "_7 = move _1|_9 = take _7.3|_8 = unwrap trusted _9|drop _7")]
    public void An_owning_variable_gets_the_case_and_the_rest_is_dropped(string matched, string expected)
    {
        string blocks = Elaborate(Pattern(matched));

        // The struct that starts as zero is dropped before it gets the case. The union is dropped only where it stayed.
        Assert.Contains($"bb1:\n  {expected.Replace("|_6 =", "|drop _6|_6 =", StringComparison.Ordinal).Replace("|", "\n  ", StringComparison.Ordinal)}\n", blocks, StringComparison.Ordinal);
        Assert.Contains("bb2:\n  drop _1\n  goto bb3", blocks, StringComparison.Ordinal);
        Assert.DoesNotContain("drop _1\n", blocks[blocks.IndexOf("bb3:", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(LendGood, "_14 = copy *_10.1")]
    [InlineData(ChangeGood, "*_11.1 = const 1")]
    [InlineData(ChangeGood, "replace *_11.0 = null Node?")]
    [InlineData(LendNode, "_14 = copy *_12.0")]
    [InlineData(ChangeNode, "*_13.0 = const 1")]
    [InlineData(ChangeNode, "_17 = take *_13.1; replace *_13.1 = null Node?")]
    public void A_lending_variable_leaves_the_union_whole(string matched, string use)
    {
        string blocks = Elaborate(Pattern($"{matched}; {use}", after: "_5 = Equal(copy _1.0, const 1); _15 = move _1"));

        Assert.DoesNotContain("drop _1\n", blocks, StringComparison.Ordinal);
        Assert.Contains("_15 = move _1", blocks, StringComparison.Ordinal);
    }

    /// <summary>Every later use of the union, where the pattern matched and after both ways.</summary>
    [Theory]
    [InlineData("_5 = Equal(copy _1.0, const 1)")]
    [InlineData("_14 = copy _1.1.1")]
    [InlineData("_18 = share _1.2.1")]
    [InlineData("_23 = borrow shared _1.1; _14 = copy *_23.1")]
    [InlineData("_24 = lend shared _1.3!trusted; _14 = copy *_24.0")]
    [InlineData("_15 = move _1")]
    [InlineData("_16 = take _1.1")]
    [InlineData("replace _1.3 = null Node?")]
    [InlineData("_19 = borrow exclusive _1; call Change [move _19] then bb4")]
    [InlineData("call Eat [move _1] then bb4")]
    public void Nothing_can_use_a_union_after_an_owning_variable_took_its_case(string use)
    {
        // A call is the end of a block.
        bool isCall = use.Contains("call ", StringComparison.Ordinal);
        string after = isCall ? $"{use}\nbb4:" : use;
        foreach (string matched in new[] { OwnGood, OwnNode })
        {
            int line = 4 + matched.Split("; ").Length;
            string moved = "moved at line 4, column 1; a struct with an object or array is moved, not copied";
            Assert.Equal([$"SS204 {line + 2}: 'r' may not have a value here; it can be {moved}"], Diagnose(Pattern(matched, after)));
            Assert.Empty(Diagnose(Pattern(matched, $"_1 = zero R; {after}")));
            if (!isCall)
            {
                Assert.Equal([$"SS200 {line}: 'r' no longer has a value; it was {moved}"], Diagnose(Pattern($"{matched}; {use}")));
                Assert.Empty(Diagnose(Pattern(matched, other: use))); // Where the pattern does not match, the union is complete.
            }
        }

        foreach (string matched in new[] { LendGood, ChangeGood, LendNode, ChangeNode })
        {
            Assert.Empty(Diagnose(Pattern(matched, after)));
        }
    }

    /// <summary>A lent variable is used in the last line. Between, something happens to the union.</summary>
    [Theory]

    // Replacing, moving and taking it.
    [InlineData("_1 = zero R", "SS208 5: 'r' cannot be assigned", true, true)]
    [InlineData("_15 = move _1", "SS201 5: 'r' cannot be moved", true, true)]
    [InlineData("_15 = zero R; _19 = borrow exclusive _1", "SS202 6: 'r' cannot be borrowed exclusively", true, true)]

    // A part of the case.
    [InlineData("_16 = take _1.1; replace _1.1 = move _16", "SS201 5: 'r.case1' cannot be moved|SS208 6: 'r.case1' cannot be assigned", true, false)]
    [InlineData("_17 = take _1.1.0; replace _1.1.0 = move _17", "SS201 5: 'r.case1.Value' cannot be moved|SS208 6: 'r.case1.Value' cannot be assigned", true, false)]
    [InlineData("_1.1.1 = const 2", "SS208 5: 'r.case1.Count' cannot be assigned", true, false)]
    [InlineData("_17 = take _1.3; replace _1.3 = move _17", "SS201 5: 'r.case3' cannot be moved|SS208 6: 'r.case3' cannot be assigned", false, true)]
    [InlineData("_1.3!trusted.0 = const 2", "SS208 5: 'r.case3.V' cannot be assigned", false, true)]

    // The tag and the other cases are not lent.
    [InlineData("_5 = Equal(copy _1.0, const 1)", "", false, false)]
    [InlineData("_18 = share _1.2.1", "", false, false)]
    public void A_union_stays_while_a_case_is_lent(string between, string expected, bool isForGood, bool isForNode)
    {
        foreach (var (matched, use, isGood, kind) in new[]
        {
            (LendGood, "_14 = copy *_10.1", true, "shared"), (ChangeGood, "*_11.1 = const 3", true, "exclusive"),
            (LendNode, "_14 = copy *_12.0", false, "shared"), (ChangeNode, "*_13.0 = const 3", false, "exclusive"),
        })
        {
            bool conflicts = isGood ? isForGood : isForNode;
            string[] found = Diagnose(Pattern($"{matched}; {between}; {use}"));
            string[] prefixes = conflicts ? expected.Split('|') : [];
            Assert.Equal(prefixes.Length, found.Length);
            Assert.All(prefixes.Zip(found), p =>
            {
                Assert.StartsWith($"{p.First}; the {kind} loan", p.Second, StringComparison.Ordinal);
                Assert.Contains(" from line 4, column 1 is still needed, because ", p.Second, StringComparison.Ordinal);
            });

            // After the last use, all of it is possible.
            Assert.Empty(Diagnose(Pattern($"{matched}; {use}; {between}")));
        }
    }

    /// <summary>A union can be read as a whole during a shared loan of a case, but not during an exclusive one.</summary>
    [Fact]
    public void A_shared_loan_of_a_case_lets_the_whole_union_be_read()
    {
        const string Read = "_20 = borrow shared _1; _14 = copy *_20.1.1";
        Assert.Empty(Diagnose(Pattern($"{LendGood}; {Read}; _14 = copy *_10.1")));
        Assert.Empty(Diagnose(Pattern($"{LendNode}; {Read}; _14 = copy *_12.0")));
        Assert.StartsWith("SS202 5: 'r' cannot be borrowed again", Assert.Single(Diagnose(Pattern($"{ChangeGood}; {Read}; *_11.1 = const 3"))), StringComparison.Ordinal);
        Assert.StartsWith("SS202 5: 'r' cannot be borrowed again", Assert.Single(Diagnose(Pattern($"{ChangeNode}; {Read}; *_13.0 = const 3"))), StringComparison.Ordinal);
    }

    /// <summary>Behind a reference, the union must be whole again before the reference ends, also where the variable owns.</summary>
    [Theory]
    [InlineData(OwnGoodOfOther)]
    [InlineData(OwnNodeOfOther)]
    public void A_union_behind_a_reference_is_assigned_again_on_every_path(string matched)
    {
        const string Error = "SS210 4: 'other' is moved here, so it must be assigned again before the method returns, on every path";
        Assert.Equal([Error], Diagnose(Pattern(matched, tested: "*_2")));
        Assert.Equal([Error], Diagnose(Pattern(matched, other: "replace *_2 = zero R", tested: "*_2")));
        Assert.Equal([Error], Diagnose(Pattern(matched, after: "_14 = const 0", tested: "*_2")));
        Assert.Empty(Diagnose(Pattern($"{matched}; replace *_2 = zero R", tested: "*_2")));
        Assert.Empty(Diagnose(Pattern(matched, after: "replace *_2 = zero R", tested: "*_2")));
    }

    /// <summary>Program 4 of part C: a state gives its object to the next state.</summary>
    [Fact]
    public void A_state_machine_moves_an_object_from_one_case_to_another() =>
        Assert.Contains(
            """
              _7 = take *_2
              drop _6
              _6 = take _7.1
              drop _7
              _17 = take _6.0
              _16 = new Good(move _17, const 0, null str?)
              _15 = new R(const 1, move _16, zero Val<Bad>, null Own<Node>?)
              replace *_2 = move _15
              goto bb3
            """,
            Elaborate(Pattern($"{OwnGoodOfOther}; _17 = take _6.0; _16 = new Good(move _17, const 0, null str?); _15 = new R(const 1, move _16, zero Bad, null Node?); replace *_2 = move _15", tested: "*_2")),
            StringComparison.Ordinal);

    /// <summary>Program 5 of part C: the variable of a pattern owns in each round, and the union gets what follows.</summary>
    [Fact]
    public void A_loop_over_a_chain_takes_one_object_in_each_round()
    {
        const string Loop = """
            fn F(r: R) -> void
              _2: bool
              _3: R
              _4: Node?
              _5: Node n
              _6: Node?
              goto bb1
            bb1:
              _2 = Equal(copy _1.0, const 3)
              branch copy _2 ? bb2 : bb3
            bb2:
              _3 = move _1
              _4 = take _3.3
              _5 = unwrap trusted _4
              storage_dead _4
              storage_dead _3
              _6 = take _5.1
              _1 = new R(const 3, zero Good, zero Bad, move _6)
              storage_dead _6
              storage_dead _5
              goto bb1
            bb3:
              storage_dead _1
              return
            """;
        Assert.Contains("  drop _3\n  _6 = take _5.1\n  _1 = new R(const 3, zero Val<Good>, zero Val<Bad>, move _6)\n  drop _5\n  goto bb1", Elaborate(Loop), StringComparison.Ordinal);

        // Without the new value, the second round finds nothing.
        Assert.StartsWith("SS204 2: 'r' may not have a value here; it can be moved at line 4", Diagnose(Loop.Replace("_1 = new R(const 3, zero Good, zero Bad, move _6)", "_4 = move _6", StringComparison.Ordinal))[0], StringComparison.Ordinal);
    }

    /// <summary>
    /// The verifier and the analyses do not know that a field is a case. So they accept a case that leaves alone, although the tag still names
    /// it, and only the lowering can prevent that (rule 12). A later use of the case itself is found, but not one of the tag.
    /// </summary>
    [Fact]
    public void Nothing_in_MIR_finds_that_only_a_case_was_taken()
    {
        Assert.Empty(Diagnose(Pattern("_9 = take _1.3; _8 = unwrap trusted _9; storage_dead _9", after: "_5 = Equal(copy _1.0, const 3)")));
        Assert.Empty(Diagnose(Pattern("_6 = take _1.1", after: "_5 = Equal(copy _1.0, const 1)")));

        Assert.StartsWith("SS204 9: 'r.case3' may not own an object here", Assert.Single(Diagnose(Pattern("_9 = take _1.3; _8 = unwrap trusted _9; storage_dead _9", after: "_12 = lend shared _1.3!trusted"))), StringComparison.Ordinal);
        Assert.StartsWith("SS204 7: 'r.case1' may not have a value here", Assert.Single(Diagnose(Pattern("_6 = take _1.1", after: "_10 = borrow shared _1.1"))), StringComparison.Ordinal);
        Assert.StartsWith("SS204 7: the struct can be incomplete here", Assert.Single(Diagnose(Pattern("_6 = take _1.1", after: "_15 = move _1"))), StringComparison.Ordinal);
    }

    /// <summary>A trusted object needs no proof, also where one shows that there is none. The program checks it when it runs.</summary>
    [Fact]
    public void A_trusted_case_needs_no_proof()
    {
        Assert.Empty(Diagnose(Pattern("_1 = zero R; _12 = lend shared _1.3!trusted; _14 = copy *_12.0")));
        Assert.Empty(Diagnose(Pattern("_9 = null Node?; _8 = unwrap trusted _9")));
        Assert.StartsWith("SS212 4: ", Assert.Single(Diagnose(Pattern("_12 = lend shared _1.3!; _14 = copy *_12.0"))), StringComparison.Ordinal);
        Assert.StartsWith("SS212 5: ", Assert.Single(Diagnose(Pattern("_9 = null Node?; _8 = unwrap _9"))), StringComparison.Ordinal);
    }

    /// <summary>The variable of a pattern has no value where the pattern did not match (rule 15).</summary>
    [Fact]
    public void A_variable_for_an_object_has_no_value_where_the_pattern_did_not_match()
    {
        Assert.Contains("has not been assigned on every path", Assert.Single(Diagnose(Pattern(OwnNode, after: "_14 = copy _8.0"))), StringComparison.Ordinal);
        Assert.Empty(Diagnose(Pattern(OwnNode, after: "_14 = copy _8.0", other: "_22 = new Node(const 8, null Node?, zero R); _8 = move _22")));
        Assert.Empty(Diagnose(Pattern(OwnGood, after: "_14 = copy _6.1"))); // Zero.
    }

    /// <summary>
    /// If a lent variable could get its object from two unions on two ways, one of the unions could be dropped at the end of a way while the
    /// variable still needs it. The ownership analysis would not see that, so the frontend must bind the variable of a pattern once.
    /// </summary>
    [Fact]
    public void A_lent_variable_is_bound_in_one_place()
    {
        var program = Parse(Pattern(
            "_15 = move _1; _12 = lend shared _15.3!trusted", other: "_15 = zero R; _12 = lend shared _1.3!trusted", after: "_14 = copy *_12.0"));
        Assert.Contains("_12 is bound by more than one statement", Assert.Single(MirVerifier.CheckLowered(program)), StringComparison.Ordinal);
    }

    /// <summary>Programs after elaboration, as a wrong lowering or a wrong analysis would write them.</summary>
    [Theory]
    [InlineData("_1 = zero R; _2 = copy _1; drop _1; drop _2", "copies _1 of type Struct(3)")]
    [InlineData("_1 = zero R; _2 = share _1; drop _1; drop _2", "shares _1 of type Struct(3)")]
    [InlineData("_1 = zero R; _3 = copy _1.1; drop _1; drop _3", "copies _1.1 of type Struct(1)")]
    [InlineData("_1 = zero R; _3 = share _1.1; drop _1; drop _3", "shares _1.1 of type Struct(1)")]
    [InlineData("_1 = zero R; _4 = copy _1.3; drop _1; drop _4", "copies _1.3 of type Nullable(Owner(0))")]
    [InlineData("_1 = zero R; _5 = share _1.2; drop _5; drop _1", null)] // Has only a string.
    [InlineData("_1 = zero R; _5 = copy _1.2; drop _5; drop _1", "copies _1.2 of type Struct(2)")]
    [InlineData("_1 = zero R; _5 = take _1.2; drop _5; drop _1", "takes _1.2 of type Struct(2)")]
    [InlineData("_1 = zero R; drop _1; drop _1", "drop of _1, which is not live")]
    [InlineData("_1 = zero R; _2 = move _1; drop _1; drop _2", "drop of _1, which is not live")]
    [InlineData("_1 = zero R; _2 = move _1; _6 = copy _1.0; drop _2", "_1, which is not live")]
    [InlineData("_1 = zero R; _3 = take _1.1; drop _3", "returns without ending [_1]")]
    [InlineData("_1 = zero R; _3 = take _1.1; drop _3; drop _1", null)]
    [InlineData("_1 = zero R; _4 = take _1.3; drop _1; drop _4", null)]
    [InlineData("_1 = zero R; _4 = take _1.3; drop _1", "returns without ending [_4]")]
    [InlineData("_1 = zero R; _1 = zero R; drop _1", "assignment to live owner _1")]
    [InlineData("_1 = zero R; _1.3 = null Node?; drop _1", "overwrites _1.3 of type Nullable(Owner(0))")]
    [InlineData("_1 = zero R; _1.1 = zero Good; drop _1", "overwrites _1.1 of type Struct(1)")]
    [InlineData("_1 = zero R; _7 = take _1.3!trusted; drop _7; drop _1", "takes _1.3!trusted of type Owner(0)")]
    [InlineData("_4 = null Node?; _1 = new R(const 3, zero Good, zero Bad, move _4); drop _4; drop _1", "drop of _4, which is not live")]
    [InlineData("_1 = new R(const 3, zero Good, zero Bad, zero Good); drop _1", "field")]

    // A loan of a case while the union is replaced, moved, taken or dropped.
    [InlineData("_1 = zero R; _8 = lend shared _1.3!trusted; drop _1; storage_dead _8", "drop of _1")]
    [InlineData("_1 = zero R; _8 = lend shared _1.3!trusted; _2 = move _1; storage_dead _8; drop _2", "move from _1")]
    [InlineData("_1 = zero R; _8 = lend shared _1.3!trusted; _4 = take _1.3; storage_dead _8; drop _4; drop _1", "move from _1.3")]
    [InlineData("_1 = zero R; _9 = borrow exclusive _1.1; _3 = take _1.1; storage_dead _9; drop _3; drop _1", "move from _1.1")]
    [InlineData("_1 = zero R; _9 = borrow exclusive _1.1; replace _1.1 = zero Good; storage_dead _9; drop _1", "write to _1.1")]
    [InlineData("_1 = zero R; _10 = borrow exclusive _1; _8 = lend shared *_10.3!trusted; replace *_10 = zero R; storage_dead _8; storage_dead _10; drop _1", "write to *_10")]
    [InlineData("_1 = zero R; _10 = borrow exclusive _1; _8 = lend shared *_10.3!trusted; _2 = take *_10; storage_dead _8; storage_dead _10; drop _2; drop _1", "move from *_10")]
    [InlineData("_1 = zero R; _10 = borrow exclusive _1; _2 = take *_10; replace *_10 = move _2; storage_dead _10; drop _1", null)]
    [InlineData("_1 = zero R; _8 = lend shared _1.3!trusted; _6 = copy _1.0; storage_dead _8; drop _1", null)]
    [InlineData("_1 = zero R; _11 = borrow shared _1; _2 = take *_11; storage_dead _11; drop _2; drop _1", "takes *_11 of type Struct(3)")]
    public void The_verifier_finds_what_a_wrong_lowering_does_with_a_union(string statements, string? error)
    {
        var program = MirText.Parse(Classes, $"""
            fn F() -> void
              _1: R r
              _2: R s
              _3: Good g
              _4: Node? n
              _5: Bad b
              _6: i32 k
              _7: Node o
              _8: lent in Node lent
              _9: ref Good good
              _10: ref R whole
              _11: in R seen
              {Lines(statements)}
              return
            fn Main() -> void
              return
            """);
        Check(error, program);
    }

    private static void Check(string? error, MirProgram program)
    {
        MirVerifier.TryVerify(program, out _, out var errors);
        Assert.True(error is null ? errors.IsEmpty : errors.FirstOrDefault("").Contains(error, StringComparison.Ordinal), $"expected '{error}' but found '{errors.FirstOrDefault()}'");
    }

    /// <summary>A field for a class case has null when another case is there, so its type must say so.</summary>
    [Theory]
    [InlineData("Node", "R: field case1 has invalid type Owner(0)")]
    [InlineData("Node?", null)]
    [InlineData("i32", null)]
    public void A_field_for_a_class_case_can_be_null(string type, string? error)
    {
        var classes = MirText.Classes($"class Node {{ V: i32 }} struct R {{ tag: i32, case1: {type} }}");
        Check(error, MirText.Parse(classes, "fn Main() -> void\n  return"));
    }
}
