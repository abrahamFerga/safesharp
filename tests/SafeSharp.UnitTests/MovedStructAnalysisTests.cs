using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// The analyses on structs with objects, as specified in ADR-0030, section 7. The programs are MIR in the notation of
/// <see cref="MirPrinter"/>, without a frontend and without the verifier. Diagnostics name the line in the method.
/// </summary>
public partial class MovedStructAnalysisTests
{
    /// <summary>What the tests call. <c>Node</c> contains itself directly and through a struct.</summary>
    private const string Library = """
        fn Eat(parsed: Parsed) -> void
          storage_dead _1
          return
        fn EatNode(node: Node?) -> void
          storage_dead _1
          return
        fn EatLink(link: Link) -> void
          storage_dead _1
          return
        fn Make() -> Parsed
          _0 = zero Parsed
          return
        fn Change(parsed: ref Parsed) -> void
          storage_dead _1
          return
        fn ChangeLink(link: ref Link) -> void
          storage_dead _1
          return
        fn ChangeNode(node: ref Node) -> void
          storage_dead _1
          return
        fn Look(parsed: in Parsed) -> i32
          _0 = copy *_1.1
          storage_dead _1
          return
        fn Length(text: str?) -> i32
          _2: bool
          _2 = is_null _1
          _0 = const 1
          storage_dead _1
          return
        fn LengthAndEat(text: str?, parsed: Parsed) -> i32
          _3: bool
          _3 = is_null _1
          _0 = const 1
          storage_dead _2
          storage_dead _1
          return
        fn LengthAndChange(text: str?, parsed: ref Parsed) -> i32
          _3: bool
          _3 = is_null _1
          _0 = const 1
          storage_dead _1
          storage_dead _2
          return
        fn Rest(parsed: ref Parsed) -> ref Link
          _0 = borrow exclusive *_1.3
          storage_dead _1
          return
        fn Main() -> i32
          _0 = const 0
          return
        """;

    private static readonly ImmutableArray<MirClass> Classes = MirText.Classes("""
        class Node { Value: i32, Next: Node?, Down: Link, Name: str? }
        struct Link { To: Node?, Weight: i32 }
        struct Parsed { Root: Node?, Count: i32, Error: str?, Inner: Link }
        """);

    [Fact]
    public void Drops_a_struct_at_the_end_of_its_scope() =>
        Assert.Equal(
            """
            bb0:
              _2 = zero Val<Parsed>
              _3 = new Parsed(null Own<Node>?, const 1, null str?, zero Val<Link>)
              drop _3
              drop _2
              drop _1
              return
            """,
            Elaborate("""
                fn F(parsed: Parsed) -> void
                  _2: Parsed a
                  _3: Parsed b
                  _2 = zero Parsed
                  _3 = new Parsed(null Node?, const 1, null str?, zero Link)
                  storage_dead _3
                  storage_dead _2
                  storage_dead _1
                  return
                """));

    [Fact]
    public void Passes_a_struct_on_instead_of_dropping_it() =>
        Assert.Equal(
            """
            bb0:
              _3 = move _1
              _4 = new Node(const 1, null Own<Node>?, move _2, null str?)
              _0 = move _3
              drop _4
              return
            """,
            Elaborate("""
                fn F(parsed: Parsed, link: Link) -> Parsed
                  _3: Parsed a
                  _4: Node node
                  _3 = move _1
                  _4 = new Node(const 1, null Node?, move _2, null str?)
                  _0 = move _3
                  storage_dead _4
                  storage_dead _3
                  storage_dead _2
                  storage_dead _1
                  return
                """));

    [Fact]
    public void Drops_a_struct_on_the_edge_where_it_was_not_moved() =>
        Assert.Equal(
            """
            bb0:
              branch copy _2 ? bb1 : bb3
            bb1:
              call Eat() [move _1] then bb2
            bb2:
              return
            bb3:
              drop _1
              goto bb2
            """,
            Elaborate("""
                fn F(parsed: Parsed, c: bool) -> void
                  branch copy _2 ? bb1 : bb2
                bb1:
                  call Eat [move _1] then bb2
                bb2:
                  storage_dead _1
                  return
                """));

    /// <summary>A struct of which only a part was moved stays live, so nothing is dropped on the edge.</summary>
    [Fact]
    public void Drops_the_rest_of_a_struct_once_if_a_part_was_moved_on_one_path() =>
        Assert.Equal(
            """
            bb0:
              branch copy _2 ? bb1 : bb2
            bb1:
              _3 = take _1.0
              drop _3
              goto bb2
            bb2:
              drop _1
              return
            """,
            Elaborate("""
                fn F(parsed: Parsed, c: bool) -> void
                  _3: Node? node
                  branch copy _2 ? bb1 : bb2
                bb1:
                  _3 = take _1.0
                  storage_dead _3
                  goto bb2
                bb2:
                  storage_dead _1
                  return
                """));

    [Fact]
    public void Drops_the_previous_struct_when_a_variable_gets_another_one() =>
        Assert.Equal(
            """
            bb0:
              drop _1
              _1 = zero Val<Parsed>
              _2 = move _1
              _1 = zero Val<Parsed>
              goto bb1
            bb1:
              drop _1
              _1 = call Make() [] then bb2
            bb2:
              drop _1
              drop _2
              return
            """,
            Elaborate("""
                fn F(parsed: Parsed) -> void
                  _2: Parsed a
                  _1 = zero Parsed
                  _2 = move _1
                  _1 = zero Parsed
                  goto bb1
                bb1:
                  _1 = call Make [] then bb2
                bb2:
                  storage_dead _1
                  storage_dead _2
                  return
                """));

    /// <summary>The backend releases what was in the place, so the analysis adds nothing.</summary>
    [Fact]
    public void Replaces_a_struct_in_an_object_or_struct_without_a_drop() =>
        Assert.Equal(
            """
            bb0:
              replace *_1.3 = move _2
              replace _3.2 = zero Val<Link>
              drop _3
              storage_dead _1
              return
            """,
            Elaborate("""
                fn F(parsed: ref Parsed, link: Link, node: Node) -> void
                  replace *_1.3 = move _2
                  replace _3.2 = zero Link
                  storage_dead _3
                  storage_dead _2
                  storage_dead _1
                  return
                """));

    [Fact]
    public void Drops_the_struct_of_the_previous_iteration_on_the_back_edge()
    {
        string blocks = Elaborate("""
            fn F(c: bool) -> void
              _2: Parsed a
              goto bb1
            bb1:
              branch copy _1 ? bb2 : bb3
            bb2:
              _2 = zero Parsed
              goto bb1
            bb3:
              storage_dead _2
              return
            """);
        Assert.Contains("bb2:\n  _2 = zero Val<Parsed>\n  drop _2\n  goto bb1", blocks, StringComparison.Ordinal);
        Assert.Equal(2, blocks.Split("drop _2").Length);
    }

    [Theory]

    // A part of a parameter, a variable or a result can leave, and the rest is dropped.
    [InlineData("_0 = take _1.0")]
    [InlineData("_6 = take _1.3; _0 = take _6.0")]
    [InlineData("_0 = take _1.3.0")]
    [InlineData("_5 = move _1; _0 = take _5.3.0")]
    [InlineData("_6 = take _1.0!!.2; _0 = take _6.0")]

    // Other parts do not matter.
    [InlineData("_4 = take _1.0; _7 = copy _1.1; _6 = take _1.3; _8 = share _1.2")]
    [InlineData("_4 = take _1.3.0; _7 = copy _1.3.1; _3 = is_null _1.0")]

    // The part or something that contains it gets a new value.
    [InlineData("_4 = take _1.0; replace _1.0 = move _4; _5 = move _1")]
    [InlineData("_4 = take _1.0; replace _1.0 = null Node?; _5 = move _1")]
    [InlineData("_4 = take _1.3.0; replace _1.3 = zero Link; _5 = move _1")]
    [InlineData("_4 = take _1.3.0; _1 = zero Parsed; _5 = move _1")]
    [InlineData("_6 = take _1.3; replace _1.3 = move _6; _7 = copy _1.3.1; _5 = move _1")]
    [InlineData("_6 = take _1.3; replace _6.0 = null Node?; replace _1.3 = move _6; _5 = move _1")]
    [InlineData("_5 = move _1; _1 = zero Parsed; _7 = copy _1.1")]

    // The place behind a reference is filled before the reference ends.
    [InlineData("_4 = take *_2.0; replace *_2.0 = move _4")]
    [InlineData("_6 = take *_2.3; replace *_2.3 = move _6")]
    [InlineData("_4 = take *_2.3.0; replace *_2.3 = zero Link")]
    [InlineData("_6 = take *_2.0!!.2; replace *_2.0!.2 = move _6")]
    [InlineData("_6 = take *_2.0!!.2; replace *_2.0 = null Node?")]
    public void Accepts(string statements)
    {
        ExpectSameOfVerifier(Straight(statements));
        Assert.Empty(Diagnose(Straight(statements)));
    }

    [Theory]

    // The whole struct.
    [InlineData("_5 = move _1; _7 = copy _1.1", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_5 = move _1; _8 = share _1.2", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_5 = move _1; _4 = take _1.0", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_5 = move _1; _5 = move _1", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_5 = move _1; replace _1.0 = null Node?", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_5 = move _1; _1.1 = const 1", "SS200 2: 'parsed' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_6 = zero Link; _5 = new Parsed(null Node?, const 1, null str?, move _6); _7 = copy _6.1", "SS200 3: 'link' no longer has a value; it was moved at line 2, column 1; a value with an object or array is moved, not copied")]

    // A part, and whatever contains it.
    [InlineData("_4 = take _1.0; _3 = is_null _1.0", "SS200 2: 'parsed.Root' no longer owns an object; it was moved at line 1, column 1")]
    [InlineData("_4 = take _1.0; _4 = take _1.0", "SS200 2: 'parsed.Root' no longer owns an object; it was moved at line 1, column 1")]
    [InlineData("_4 = take _1.0; _7 = copy _1.0!!.0", "SS200 2: 'parsed.Root' no longer owns an object; it was moved at line 1, column 1")]
    [InlineData("_4 = take _1.0; _10 = hold _1.0; storage_dead _10", "SS200 2: 'parsed.Root' no longer owns an object; it was moved at line 1, column 1")]
    [InlineData("_4 = take _1.0; check _1.0!!.0", "SS200 2: 'parsed.Root' no longer owns an object; it was moved at line 1, column 1")]
    [InlineData("_4 = take _1.0; _5 = move _1", "SS200 2: the struct is incomplete here; 'parsed.Root' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.0; _17 = borrow shared _1; _7 = copy *_17.1", "SS200 2: the struct is incomplete here; 'parsed.Root' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.3.0; _6 = take _1.3", "SS200 2: the struct is incomplete here; 'parsed.Inner.To' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.3.0; _5 = move _1", "SS200 2: the struct is incomplete here; 'parsed.Inner.To' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_6 = take _1.0!!.2; _4 = take _1.0", "SS200 2: the object is incomplete here; 'parsed.Root.Down' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.0!!.2.0; _4 = take _1.0", "SS200 2: the object is incomplete here; 'parsed.Root.Down.To' was moved at line 1, column 1 and must be assigned again before")]

    // Every part of a struct that was taken, because C# still has the values there.
    [InlineData("_6 = take _1.3; _7 = copy _1.3.1", "SS200 2: 'parsed.Inner' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_6 = take _1.3; _1.3.1 = const 1", "SS200 2: 'parsed.Inner' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_6 = take _1.3; replace _1.3.0 = null Node?", "SS200 2: 'parsed.Inner' no longer has a value; it was moved at line 1, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_6 = take _1.3; _17 = borrow shared _1; _7 = copy *_17.1", "SS200 2: the struct is incomplete here; 'parsed.Inner' was moved at line 1, column 1 and must be assigned again before")]

    // Assigning another part, or one of two, is not enough.
    [InlineData("_4 = take _1.0; replace _1.3.0 = null Node?; _5 = move _1", "SS200 3: the struct is incomplete here; 'parsed.Root' was moved at line 1, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.0; _4 = take _1.3.0; replace _1.0 = null Node?; _5 = move _1", "SS200 4: the struct is incomplete here; 'parsed.Inner.To' was moved at line 2, column 1 and must be assigned again before")]

    // Behind a reference.
    [InlineData("_4 = take *_2.0", "SS210 1: 'other.Root' is moved here, so it must be assigned again before the method returns, on every path")]
    [InlineData("_6 = take *_2.3", "SS210 1: 'other.Inner' is moved here, so it must be assigned again before the method returns, on every path")]
    [InlineData("_4 = take *_2.3.0", "SS210 1: 'other.Inner.To' is moved here, so it must be assigned again before the method returns, on every path")]
    [InlineData("_6 = take *_2.0!!.2", "SS210 1: 'other.Root.Down' is moved here, so it must be assigned again before the method returns, on every path")]
    [InlineData("_4 = take *_2.3.0; replace *_2.0 = null Node?", "SS210 1: 'other.Inner.To' is moved here, so it must be assigned again before the method returns, on every path")]
    [InlineData("_9 = borrow exclusive _1; _4 = take *_9.0; _7 = copy _1.1", "SS210 2: 'reference.Root' is moved here, so it must be assigned again while 'reference' refers to it, on every path")]
    public void Rejects(string statements, string expected)
    {
        Assert.Equal([expected], Diagnose(Straight(statements)));
        ExpectSameOfVerifier(Straight(statements));
        Assert.Null(OwnershipAnalysis.Run(ReferenceLiveness.Run(Parse(Straight(statements)))).Program);
    }

    /// <param name="moved">What happens on one of two paths before <paramref name="used"/>.</param>
    [Theory]
    [InlineData("_5 = move _1", "_7 = copy _1.1", "SS204 'parsed' may not have a value here; it can be moved at line 2, column 1; a value with an object or array is moved, not copied")]
    [InlineData("_4 = take _1.0", "_3 = is_null _1.0", "SS204 'parsed.Root' may not own an object here; it can be moved at line 2, column 1")]
    [InlineData("_4 = take _1.3.0", "_5 = move _1", "SS204 the struct can be incomplete here; 'parsed.Inner.To' was moved at line 2, column 1 and must be assigned again before")]
    [InlineData("_4 = take _1.3.0", "_1 = zero Parsed", null)]
    [InlineData("_4 = take _1.3.0", "_7 = copy _1.3.1", null)]
    [InlineData("_4 = take _1.0; replace _1.0 = null Node?", "_5 = move _1", null)]
    public void Moves_on_one_path_count_after_the_join(string moved, string used, string? expected)
    {
        string source = Signature + $"""

              branch copy _3 ? bb1 : bb2
            bb1:
              {Lines(moved)}
              goto bb2
            bb2:
              {used}
              _0 = null Node?
            {Ends}
            """;
        Assert.Equal(expected is null ? [] : [expected], Diagnose(source).Select(d => Regex.Replace(d, @"^(SS\d+) \d+:", "$1")));
    }

    /// <summary>Both the program and C# have null in a part if the value that was moved out of it is null.</summary>
    [Theory]
    [InlineData("_4 = take _1.0; _3 = is_null _4", "_5 = move _1", true)]
    [InlineData("_4 = take _1.3.0; _3 = is_null _4", "_6 = take _1.3", true)]
    [InlineData("_4 = take _1.3.0; _11 = move _4; _3 = is_null _11", "_6 = take _1.3", true)]
    [InlineData("_4 = take *_2.3.0; _3 = is_null _4", "_7 = copy *_2.3.1", true)]
    [InlineData("_4 = take _1.0; _4 = null Node?; _3 = is_null _4", "_5 = move _1", false)]
    [InlineData("_4 = take _1.0; _6 = new Link(move _4, const 1); _3 = is_null _6.0", "_5 = move _1", false)]
    [InlineData("_4 = take _1.0; _3 = is_null _4!!.1", "_5 = move _1", false)]

    // A struct is never null, and what one part of it is says nothing about the others.
    [InlineData("_6 = take _1.3; _3 = is_null _6.0", "_7 = copy _1.3.1", false)]
    [InlineData("_6 = take _1.3; _3 = is_null _6.0", "_5 = move _1", false)]
    public void A_part_is_whole_again_if_its_value_was_null(string before, string ifNull, bool isAccepted)
    {
        // On the other path, the place behind the reference gets its value again.
        string source = Signature + $"""

              {Lines(before)}
              branch copy _3 ? bb1 : bb2
            bb1:
              {ifNull}
              goto bb3
            bb2:
              replace *_2 = zero Parsed
              goto bb3
            bb3:
              _0 = null Node?
            {Ends}
            """;
        Assert.Equal(isAccepted ? [] : ["SS200"], Diagnose(source).Select(d => d[..5]));
    }

    [Fact]
    public void A_part_behind_a_reference_must_be_filled_on_every_path()
    {
        string source = Signature + $"""

              _4 = take *_2.0
              branch copy _3 ? bb1 : bb2
            bb1:
              replace *_2.0 = move _4
              goto bb2
            bb2:
              _0 = null Node?
            {Ends}
            """;
        Assert.Equal(["SS210 1: 'other.Root' is moved here, so it must be assigned again before the method returns, on every path"], Diagnose(source));
        Assert.Empty(Diagnose(source.Replace("bb2:", "bb2:\n  replace *_2.0 = null Node?", StringComparison.Ordinal)));
    }

    [Fact]
    public void Describes_structs_that_have_no_name() =>
        Assert.Equal(
            [
                "SS210 4: a part of the struct that the call returns by reference is moved here, so it must be assigned again while the reference that the call returned refers to it, on every path",
                "SS200 7: a part of a new struct no longer owns an object; it was moved at line 6, column 1",
            ],
            Diagnose("""
                fn F(other: ref Parsed) -> void
                  _2: ref Parsed
                  _3: ref Link
                  _4: Node? node
                  _5: Parsed
                  _6: bool
                  _2 = borrow exclusive *_1
                  _3 = call Rest [move _2] then next
                  _6 = const true
                  _4 = take *_3.0
                  _5 = zero Parsed
                  _4 = take _5.0
                  _6 = is_null _5.0
                  storage_dead _5
                  storage_dead _4
                  storage_dead _1
                  return
                """));

    [Fact]
    public void Moving_in_a_loop_is_found_in_the_second_iteration()
    {
        string source = Signature + $"""

              goto bb1
            bb1:
              branch copy _3 ? bb2 : bb3
            bb2:
              _4 = take _1.3.0
              goto bb1
            bb3:
              _0 = null Node?
            {Ends}
            """;
        Assert.Equal(["SS204 3: 'parsed.Inner.To' may not own an object here; it can be moved at line 3, column 1"], Diagnose(source));
        Assert.Empty(Diagnose(source.Replace("_4 = take _1.3.0", "_4 = take _1.3.0\n  replace _1.3.0 = null Node?", StringComparison.Ordinal)));
    }

    /// <param name="statements">The last one, after <c>/**/</c>, needs the loan. Without it, the program is right.</param>
    [Theory]

    // Moving the whole struct.
    [InlineData("_13 = borrow exclusive _1.3; _5 = move _1 /**/ _7 = copy *_13.1", "SS201")]
    [InlineData("_18 = borrow shared _1.3; _5 = move _1 /**/ _7 = copy *_18.1", "SS201")]
    [InlineData("_14 = borrow shared _1.0; _5 = move _1 /**/ _3 = is_null *_14", "SS201")]
    [InlineData("_12 = borrow exclusive _1.0!!; _5 = move _1 /**/ *_12.0 = const 1", "SS201")]
    [InlineData("_19 = borrow shared _1.2; _5 = move _1 /**/ _3 = is_null *_19", "SS201")]
    [InlineData("_9 = borrow exclusive _1; _13 = borrow exclusive *_9.3; _5 = move _1 /**/ *_13.1 = const 1", "SS201")]
    [InlineData("_13 = borrow exclusive _1.3; call Eat [move _1] /**/ *_13.1 = const 1", "SS201")]
    [InlineData("_6 = zero Link; _18 = borrow shared _6; _5 = new Parsed(null Node?, const 1, null str?, move _6) /**/ _7 = copy *_18.1", "SS201")]
    [InlineData("_6 = zero Link; _18 = borrow shared _6; replace *_2.3 = move _6 /**/ _7 = copy *_18.1", "SS201")]
    [InlineData("_9 = borrow exclusive _1; _13 = call Rest [move _9]; _5 = move _1 /**/ *_13.1 = const 1", "SS201")]

    // Taking the part, something in it, or something around it.
    [InlineData("_13 = borrow exclusive _1.3; _6 = take _1.3 /**/ *_13.1 = const 1", "SS201")]
    [InlineData("_13 = borrow exclusive _1.3; _4 = take _1.3.0 /**/ *_13.1 = const 1", "SS201")]
    [InlineData("_18 = borrow shared _1.3; _4 = take _1.3.0 /**/ _7 = copy *_18.1", "SS201")]
    [InlineData("_14 = borrow shared _1.3.0; _6 = take _1.3 /**/ _3 = is_null *_14", "SS201")]
    [InlineData("_12 = borrow exclusive _1.0!!; _4 = take _1.0 /**/ *_12.0 = const 1", "SS201")]
    [InlineData("_13 = borrow exclusive _1.0!!.2; _4 = take _1.0 /**/ *_13.1 = const 1", "SS201")]
    [InlineData("_12 = borrow exclusive _1.0!!; _6 = take _1.0!!.2 /**/ *_12.0 = const 1", "SS201")]
    [InlineData("_13 = borrow exclusive *_2.3; _4 = take *_2.3.0; replace *_2 = zero Parsed /**/ *_13.1 = const 1", "SS201", "SS208")]

    // Replacing and assigning, which drop what was there.
    [InlineData("_13 = borrow exclusive _1.3; _1 = zero Parsed /**/ *_13.1 = const 1", "SS208")]
    [InlineData("_13 = borrow exclusive _1.3; _1 = call Make [] /**/ *_13.1 = const 1", "SS208")]
    [InlineData("_13 = borrow exclusive _1.3; replace _1.3 = zero Link /**/ *_13.1 = const 1", "SS208")]
    [InlineData("_18 = borrow shared _1.3; replace _1.3.0 = null Node? /**/ _7 = copy *_18.1", "SS208")]
    [InlineData("_14 = borrow shared _1.3.0; replace _1.3 = zero Link /**/ _3 = is_null *_14", "SS208")]
    [InlineData("_12 = borrow exclusive _1.0!!; replace _1.0 = null Node? /**/ *_12.0 = const 1", "SS208")]
    [InlineData("_12 = borrow exclusive *_2.0!!; replace *_2 = zero Parsed /**/ *_12.0 = const 1", "SS208")]

    // Reading and borrowing.
    [InlineData("_9 = borrow exclusive _1; _7 = copy _1.1 /**/ *_9.1 = const 1", "SS208")]
    [InlineData("_9 = borrow exclusive _1; _8 = share _1.2 /**/ *_9.1 = const 1", "SS208")]
    [InlineData("_13 = borrow exclusive _1.3; _3 = is_null _1.3.0 /**/ *_13.1 = const 1", "SS208")]
    [InlineData("_13 = borrow exclusive _1.3; _17 = borrow shared _1; _7 = copy *_17.1 /**/ *_13.1 = const 1", "SS202")]
    [InlineData("_13 = borrow exclusive _1.3; _9 = borrow exclusive _1; *_9.1 = const 1 /**/ *_13.1 = const 1", "SS202")]
    [InlineData("_18 = borrow shared _1.3; _9 = borrow exclusive _1; call Change [move _9] /**/ _7 = copy *_18.1", "SS202")]
    public void A_struct_stays_while_a_part_is_borrowed(string statements, params string[] expected)
    {
        ExpectSameOfVerifier(Straight(statements.Split(" /**/ ")[0]));
        ExpectSameOfVerifier(Straight(statements.Replace(" /**/ ", "; ", StringComparison.Ordinal)));
        Assert.Equal(expected, FindLoans(statements.Replace(" /**/ ", "; ", StringComparison.Ordinal)).Select(d => d[..5]));
    }

    /// <summary>What C# has already loaded stays in its place, also if a struct around it would leave.</summary>
    [Theory]
    [InlineData("_1.0", "_4 = take _1.0", "SS201")]
    [InlineData("_1.0", "_5 = move _1", "SS201")]
    [InlineData("_1.3.0", "_6 = take _1.3", "SS201")]
    [InlineData("_1.0!!.2.0", "_6 = take _1.0!!.2", "SS201")]
    [InlineData("_1.0!!.2.0", "_5 = move _1", "SS201")]
    [InlineData("_1.3.0", "replace _1.3 = zero Link", "SS208")]
    [InlineData("_1.0", "_1 = zero Parsed", "SS208")]
    [InlineData("_1.0", "_9 = borrow exclusive _1; *_9.1 = const 1", "SS202")]
    public void A_struct_stays_while_a_part_is_held(string held, string statements, string expected)
    {
        Assert.Empty(FindLoans($"_10 = hold {held}; storage_dead _10; {statements}"));
        Assert.Equal([expected], FindLoans($"_10 = hold {held}; {statements}; storage_dead _10").Select(d => d[..5]));
    }

    /// <summary>Different fields share nothing, and what is inside an object can change while the object is held.</summary>
    [Theory]
    [InlineData("_13 = borrow exclusive _1.3; _4 = take _1.0; replace _1.0 = null Node?; _1.1 = const 1; _8 = share _1.2; *_13.1 = const 1")]
    [InlineData("_12 = borrow exclusive _1.0!!; _6 = take _1.3; replace _1.3 = zero Link; *_12.0 = const 1")]
    [InlineData("_12 = borrow exclusive _1.0!!; _13 = borrow exclusive _1.3; *_12.0 = const 1; *_13.1 = const 1")]
    [InlineData("_14 = borrow shared _1.3.0; _1.3.1 = const 1; _3 = is_null *_14")]
    [InlineData("_18 = borrow shared _1.3; _17 = borrow shared _1; _3 = is_null _1.3.0; _7 = copy *_18.1; _7 = copy *_17.1")]
    [InlineData("_9 = borrow exclusive _1; _4 = take *_9.0; replace *_9.0 = move _4; _5 = move _1")]
    [InlineData("_10 = hold _1.0; _6 = take _1.3; storage_dead _10")]
    [InlineData("_10 = hold _1.0; _1.1 = const 1; storage_dead _10")]
    [InlineData("_10 = hold _1.0; _6 = take _1.0!!.2; storage_dead _10")]
    [InlineData("_10 = hold _1.0; replace _1.0!!.2 = zero Link; storage_dead _10")]
    public void Different_parts_do_not_conflict(string statements)
    {
        ExpectSameOfVerifier(Straight(statements));
        Assert.Empty(FindLoans(statements));
    }

    [Fact]
    public void Messages_name_both_places() =>
        Assert.Equal(
            ["SS201 2: 'parsed.Inner' cannot be moved; the shared loan of 'parsed.Inner.To' from line 1, column 1 is still needed, because 'shared' is used at line 3, column 1"],
            FindLoans("_14 = borrow shared _1.3.0; _6 = take _1.3; _3 = is_null *_14"));

    [Fact]
    public void A_part_of_a_variable_cannot_be_returned_by_reference()
    {
        var program = Parse("""
            fn F(parsed: Parsed) -> ref Link
              _0 = borrow exclusive _1.3
              storage_dead _1
              return
            """);
        Assert.Equal(["SS203 1: 'parsed.Inner' cannot be returned by reference, because 'parsed' belongs to the method and ends with it"], Format(BorrowAnalysis.Run(program)));
    }

    /// <param name="tested">The place that a comparison has shown to have an object.</param>
    /// <param name="unproven">What the message names, or null if the use is proven.</param>
    [Theory]
    [InlineData("_1.0", "", "_7 = copy _1.0!.0", null)]
    [InlineData("_1.0", "", "_7 = copy _1.3.0!.0", "'parsed.Inner.To'")]
    [InlineData("_1.3.0", "", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("*_2.3.0", "", "_7 = copy *_2.3.0!.0", null)]

    // The struct moves with what is known about it.
    [InlineData("_1.0", "_5 = move _1", "_7 = copy _5.0!.0", null)]
    [InlineData("_1.3.0", "_5 = move _1", "_7 = copy _5.0!.0", "'copy.Root'")]
    [InlineData("_1.0", "replace *_2 = move _1", "_7 = copy *_2.0!.0", null)]
    [InlineData("_1.3.0", "_6 = take _1.3", "_7 = copy _6.0!.0", null)]
    [InlineData("_1.0!!.2.0", "_6 = take _1.0!.2", "_7 = copy _6.0!.0", null)]
    [InlineData("_1.0", "_4 = take _1.0", "_7 = copy _4!.0", null)]
    [InlineData("_1.0", "_4 = take _1.0", "_15 = unwrap _4", null)]

    // The place has another value.
    [InlineData("_1.0", "_1 = zero Parsed", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.0", "_5 = move _1; _1 = zero Parsed", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.0", "_1 = call Make []", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.0", "_4 = take _1.0; replace _1.0 = null Node?", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.3.0", "_6 = take _1.3; replace _1.3 = zero Link", "_7 = copy _1.3.0!.0", "'parsed.Inner.To'")]
    [InlineData("_1.3.0", "replace _1.3 = zero Link", "_7 = copy _1.3.0!.0", "'parsed.Inner.To'")]
    [InlineData("_1.3.0", "replace *_2.3 = zero Link", "_7 = copy _1.3.0!.0", null)]
    [InlineData("_1.0", "replace _1.3 = zero Link", "_7 = copy _1.0!.0", null)]
    [InlineData("*_2.0", "replace *_2 = zero Parsed", "_7 = copy *_2.0!.0", "'other.Root'")]
    [InlineData("*_2.0", "replace *_2 = move _1", "_7 = copy *_2.0!.0", "'other.Root'")]
    [InlineData("_1.0", "_6 = zero Link", "_7 = copy _6.0!.0", "'link.To'")]

    // Through a reference, and after it.
    [InlineData("_1.0", "_9 = borrow exclusive _1", "_7 = copy *_9.0!.0", null)]
    [InlineData("_1.0", "_9 = borrow exclusive _1; replace *_9.0 = null Node?", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.0", "_9 = borrow exclusive _1; *_9.1 = const 1", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.0", "_13 = borrow exclusive _1.3; *_13.1 = const 1", "_7 = copy _1.0!.0", null)]
    [InlineData("_1.0", "_17 = borrow shared _1; _7 = copy *_17.0!.0", "_7 = copy _1.0!.0", null)]

    // Calls.
    [InlineData("_1.0", "_9 = borrow exclusive _1; call Change [move _9]", "_7 = copy _1.0!.0", "'parsed.Root'")]
    [InlineData("_1.3.0", "_13 = borrow exclusive _1.3; call ChangeLink [move _13]", "_7 = copy _1.3.0!.0", "'parsed.Inner.To'")]
    [InlineData("_1.0", "_13 = borrow exclusive _1.3; call ChangeLink [move _13]", "_7 = copy _1.0!.0", null)]
    [InlineData("_1.0", "_17 = borrow shared _1; _7 = call Look [move _17]", "_7 = copy _1.0!.0", null)]
    [InlineData("_1.0", "_12 = borrow exclusive _1.0!; call ChangeNode [move _12]", "_7 = copy _1.0!.0", null)]
    [InlineData("_1.0!!.2.0", "_12 = borrow exclusive _1.0!; call ChangeNode [move _12]", "_7 = copy _1.0!.2.0!.0", "'parsed.Root.Down.To'")]
    [InlineData("_1.0", "_9 = borrow exclusive _1; _13 = call Rest [move _9]; *_13.1 = const 1", "_7 = copy _1.0!.0", "'parsed.Root'")]

    // A new struct says nothing about what is in it. That could be known, but nothing needs it.
    [InlineData("_1.3.0", "_6 = take _1.3; _5 = new Parsed(null Node?, const 1, null str?, move _6)", "_7 = copy _5.3.0!.0", "'copy.Inner.To'")]
    public void Knows_which_parts_have_an_object(string tested, string statements, string use, string? unproven)
    {
        string source = Signature + $"""

              _3 = is_null {tested}
              branch copy _3 ? bb1 : bb2
            bb1:
              fail
            bb2:
              {Lines(statements.Length == 0 ? use : $"{statements}; {use}")}
              _0 = null Node?
            {Ends}
            """;
        var program = ReferenceLiveness.Run(Parse(source));
        ExpectSameOfVerifier(source);
        Assert.Empty(OwnershipAnalysis.Run(program).Diagnostics);
        var found = NullAnalysis.Run(program);
        if (unproven is null)
        {
            Assert.Empty(found);
        }
        else
        {
            var diagnostic = Assert.Single(found);
            Assert.Equal(DiagnosticCodes.MayBeNull, diagnostic.Code);
            Assert.StartsWith($"{unproven} can be null here;", diagnostic.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>What one path proves does not hold after a join with another one.</summary>
    [Theory]
    [InlineData("replace _1.3.0 = null Node?", "'parsed.Inner.To'")]
    [InlineData("replace _1.3 = zero Link", "'parsed.Inner.To'")]
    [InlineData("_1 = zero Parsed", "'parsed.Inner.To'")]
    [InlineData("replace _1.0 = null Node?", null)]
    public void Knows_nothing_after_a_join_with_a_path_that_changed_the_struct(string statements, string? unproven)
    {
        string source = Signature + $"""

              check _1.3.0!!.0
              branch copy _3 ? bb1 : bb2
            bb1:
              {statements}
              goto bb2
            bb2:
              _7 = copy _1.3.0!.0
              _0 = null Node?
            {Ends}
            """;
        var found = NullAnalysis.Run(Parse(source)).Select(d => d.Message.Split(' ')[0]);
        Assert.Equal(unproven is null ? [] : [unproven], found);
    }

    /// <param name="shares">How many strings the method counts in the end: none if the call gets the place itself.</param>
    [Theory]
    [InlineData("_20 = share _1.2; _7 = call Length [move _20]", 0)]
    [InlineData("_20 = share _1.0!!.3; _7 = call Length [move _20]", 0)]
    [InlineData("_20 = share *_2.2; _7 = call Length [move _20]", 0)]
    [InlineData("_20 = share _1.2; _7 = copy _1.1; _7 = call Length [move _20]", 0)]
    [InlineData("_4 = take _1.0; _20 = share _1.2; _7 = call Length [move _20]", 0)]

    // Between the share and the call, the struct is moved, taken from, replaced or dropped.
    [InlineData("_20 = share _1.2; _5 = move _1; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.2; _1 = zero Parsed; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.2; storage_dead _1; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.2; replace _1.2 = null str?; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.2; _9 = borrow exclusive _1; replace *_9 = zero Parsed; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.0!!.3; _4 = take _1.0; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share _1.0!!.3; replace _1.0 = null Node?; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share *_2.2; replace *_2 = zero Parsed; _7 = call Length [move _20]", 1)]
    [InlineData("_20 = share *_2.0!!.3; _4 = take *_2.0; replace *_2.0 = null Node?; _7 = call Length [move _20]", 1)]

    // Another field would not matter, but nothing needs to know that.
    [InlineData("_20 = share _1.2; _4 = take _1.0; _7 = call Length [move _20]", 1)]

    // By the call itself.
    [InlineData("_20 = share _1.2; _7 = call LengthAndEat [move _20, move _1]", 1)]
    [InlineData("_20 = share _1.2; _9 = borrow exclusive _1; _7 = call LengthAndChange [move _20, move _9]", 1)]

    // The owner has another name here.
    [InlineData("_17 = borrow shared _1; _20 = share *_17.2; _7 = call Length [move _20]", 1)]
    public void Lends_a_string_of_a_struct_that_stays(string statements, int shares)
    {
        var program = StringLending.Run(Parse(Straight(statements)));
        Assert.Equal(MirTypeKind.SharedReference, program.Methods.Single(m => m.Name == "Length()").Locals[1].Type.Kind);

        var marked = ReferenceLiveness.Run(program);
        var result = OwnershipAnalysis.Run(marked);
        Assert.Empty(result.Diagnostics);
        Assert.Empty(BorrowAnalysis.Run(marked));
        Assert.Equal(shares, Blocks(result.Program!).Split(" = share ").Length - 1);
    }

    /// <summary>
    /// C# still has the numbers and strings of a struct that left, and the program has zero. So only a new value for the whole
    /// struct makes it usable: not one for a part, and not null in a part of the struct that left.
    /// </summary>
    [Fact]
    public void Only_a_whole_new_struct_fills_the_place_of_one_that_left()
    {
        // var u = h.F; if (u.Value == null) use h.F.Count;
        string tested = Signature + $"""

              _6 = take _1.3
              _3 = is_null _6.0
              branch copy _3 ? bb1 : bb2
            bb1:
              _7 = copy _1.3.1
              goto bb2
            bb2:
              _0 = null Node?
            {Ends}
            """;
        Assert.Equal(["SS200 4"], Diagnose(tested).Select(d => d[..7]));
        Assert.Empty(Diagnose(tested.Replace("  _7 =", "  replace _1.3 = zero Link\n  _7 =", StringComparison.Ordinal)));

        // var w = h.F; h.F.Value = new Node(6); and the same for a variable that moved as a whole.
        foreach (string moved in (string[])["_6 = take _1.3", "_6 = take *_2.3", "_6 = zero Link; _18 = borrow shared _6; _7 = copy *_18.1; replace *_2.3 = move _6"])
        {
            string part = moved.Contains("*_2.3 =", StringComparison.Ordinal) ? "_6" : moved.Split("take ")[1];
            string assigned = $"{moved}; _15 = new Node(const 6, null Node?, zero Link, null str?); _16 = wrap _15; replace {part}.0 = move _16";
            Assert.Contains($"SS200 {assigned.Split("; ").Length}", Diagnose(Straight(assigned)).Select(d => d[..7]));
        }
    }

    /// <summary>The variables of <see cref="Straight"/>.</summary>
    private const string Signature = """
        fn F(parsed: Parsed, other: ref Parsed, c: bool) -> Node?
          _4: Node? node
          _5: Parsed copy
          _6: Link link
          _7: i32 n
          _8: str? text
          _9: ref Parsed reference
          _10: hold
          _11: Node? second
          _12: ref Node object
          _13: ref Link part
          _14: in Node? shared
          _15: Node owner
          _16: Node? wrapped
          _17: in Parsed all
          _18: in Link linked
          _19: in str? lent
          _20: str?
          _21: str?
        """;

    private const string Ends = """
          storage_dead _21
          storage_dead _20
          storage_dead _16
          storage_dead _15
          storage_dead _11
          storage_dead _8
          storage_dead _6
          storage_dead _5
          storage_dead _4
          storage_dead _2
          storage_dead _1
          return
        """;

    /// <summary>A method that gives every variable a value and then runs these statements. The first one is in line 1.</summary>
    private static string Straight(string statements)
    {
        string body = Lines(statements);
        string result = statements.Contains("_0 =", StringComparison.Ordinal) ? "" : "\n  _0 = null Node?";
        return $"{Signature}\n  {body}{result}\n{Ends}";
    }

    /// <summary>A line for each statement. A call ends a block, and the next block follows it.</summary>
    private static string Lines(string statements) =>
        string.Join("\n  ", statements.Split("; ").Select(s => s.Contains("call ", StringComparison.Ordinal) ? $"{s} then next" : s));

    /// <summary>
    /// The verifier shares no code with the analyses. It must accept what both of them accept, and refuse what only the one for loans
    /// refuses.
    /// </summary>
    private static void ExpectSameOfVerifier(string source)
    {
        var program = ReferenceLiveness.Run(Parse(source));
        Assert.Empty(MirVerifier.CheckLowered(program));
        if (OwnershipAnalysis.Run(program).Program is { } elaborated)
        {
            bool isAccepted = MirVerifier.TryVerify(elaborated, out _, out var errors);
            Assert.True(isAccepted == BorrowAnalysis.Run(program).IsEmpty, string.Join('\n', errors));
        }
    }

    private static MirProgram Parse(string source) => MirText.Parse(Classes, $"{source}\n{Library}");

    /// <summary>What the ownership analysis finds after the ends of the references were marked.</summary>
    private static string[] Diagnose(string source) => Format(OwnershipAnalysis.Run(ReferenceLiveness.Run(Parse(source))).Diagnostics);

    private static string[] FindLoans(string statements) => Format(BorrowAnalysis.Run(ReferenceLiveness.Run(Parse(Straight(statements)))));

    private static string[] Format(IEnumerable<CompilerDiagnostic> diagnostics) =>
        [.. diagnostics.Select(d => $"{d.Code} {d.Span!.StartLine}: {d.Message}")];

    /// <summary>The blocks of the first method after elaboration.</summary>
    private static string Elaborate(string source)
    {
        ExpectSameOfVerifier(source);
        var result = OwnershipAnalysis.Run(Parse(source));
        Assert.Empty(result.Diagnostics);
        return Blocks(result.Program!);
    }

    private static string Blocks(MirProgram program)
    {
        string method = MirPrinter.Print(program).ReplaceLineEndings("\n").Split("fn ")[1];
        return Regex.Replace(method[method.IndexOf("  bb0:", StringComparison.Ordinal)..].TrimEnd(), "^  ", "", RegexOptions.Multiline);
    }
}

/// <summary>
/// Random methods with structs that have objects. Every path of a method is followed to find each wrong use of a place that
/// was moved, and the analysis must find the same. A method that all analyses accept then runs twice along random paths: as
/// native code after elaboration, where a move leaves null or zero, and as in C#, where it copies references and structs.
/// Both must see the same values, and the native one must free everything exactly once. Set SAFESHARP_MIR_SEED and
/// SAFESHARP_MIR_COUNT as for <see cref="RandomMirTests"/>.
/// </summary>
public class RandomMovedStructTests
{
    private const int FirstReference = 12;

    private static readonly Dictionary<string, string[]> Fields = new()
    {
        ["Node"] = ["i32", "Node?", "Link", "str?"],
        ["Link"] = ["Node?", "i32"],
        ["Parsed"] = ["Node?", "i32", "str?", "Link"],
    };

    private static readonly ImmutableArray<MirClass> Classes = MirText.Classes("""
        class Node { Value: i32, Next: Node?, Down: Link, Name: str? }
        struct Link { To: Node?, Weight: i32 }
        struct Parsed { Root: Node?, Count: i32, Error: str?, Inner: Link }
        """);

    [Theory]
    [InlineData(0, 2_800)]
    [InlineData(1, 2_000)]
    [InlineData(2, 1_500)]
    public void Analysis_finds_what_every_path_shows_and_accepted_methods_behave_as_in_CSharp(int referenceCount, int minimumAccepted)
    {
        int firstSeed = Setting("SAFESHARP_MIR_SEED", 0);
        int count = Setting("SAFESHARP_MIR_COUNT", 4_000);
        int accepted = 0;
        int rejected = 0;
        int imprecise = 0;
        int lent = 0;
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            string source = new Generator(new Random(seed), referenceCount).Generate();
            try
            {
                var lowered = MirText.Parse(Classes, source);
                var program = ReferenceLiveness.Run(lowered);
                var ownership = OwnershipAnalysis.Run(program);
                imprecise += CompareWithPaths(program.Methods[0], ownership.Diagnostics) ? 0 : 1;
                if (!ownership.Diagnostics.IsEmpty || !BorrowAnalysis.Run(program).IsEmpty)
                {
                    rejected++;
                    if (ownership.Program is { } refused)
                    {
                        Assert.False(MirVerifier.TryVerify(refused, out _, out _), "the verifier accepts it");
                    }

                    continue;
                }

                accepted++;
                Assert.Equal([], MirVerifier.CheckLowered(lowered));
                Assert.True(MirVerifier.TryVerify(ownership.Program!, out _, out var errors), string.Join("\n", errors));
                bool isProven = NullAnalysis.Run(program).IsEmpty;
                var native = ReferenceLiveness.Run(StringLending.Run(lowered));
                var elaborated = OwnershipAnalysis.Run(native);
                Assert.Empty(elaborated.Diagnostics);
                Assert.Empty(BorrowAnalysis.Run(native));
                Assert.True(MirVerifier.TryVerify(elaborated.Program!, out _, out var others), string.Join("\n", others));
                lent += native.Methods[0].Locals.Any(l => l.Type is { Kind: MirTypeKind.SharedReference, Element.IsText: true }) ? 1 : 0;
                for (int walk = 0; walk < 4; walk++)
                {
                    string[] inCSharp = new Machine(program, isNative: false, isProven, walk).Run();
                    foreach (var compiled in (MirProgram[])[ownership.Program!, elaborated.Program!])
                    {
                        string[] actual = new Machine(compiled, isNative: true, isProven, walk).Run();
                        int common = Math.Min(inCSharp.Length, actual.Length);
                        Assert.Equal(inCSharp[..common], actual[..common]);
                        Assert.True(inCSharp.Length == actual.Length || common >= Machine.MaxEvents, "one of them ends early");
                    }
                }
            }
            catch (Exception e) when (e is Xunit.Sdk.XunitException or InvalidOperationException)
            {
                Assert.Fail($"seed {seed}: {e.Message}\n{source}");
            }
        }

        if (count >= 4_000)
        {
            // Guards against a generator that only explores one side.
            Assert.InRange((long)accepted * 4_000 / count, minimumAccepted, 3_600);
            Assert.InRange((long)imprecise * 4_000 / count, 0, 8);
            Assert.True((long)lent * 4_000 / count > 30, $"only {lent} methods lend a string");
        }

        static int Setting(string name, int defaultValue) =>
            Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : defaultValue;
    }

    /// <returns>
    /// Whether both are the same. The analysis can report more, because a join forgets who has a moved value if that differs.
    /// </returns>
    private static bool CompareWithPaths(MirMethod method, ImmutableArray<CompilerDiagnostic> diagnostics)
    {
        var (uses, gaps) = new Paths(method).Find();
        int[] reportedUses = [.. diagnostics.Where(d => d.Code is "SS200" or "SS204").Select(d => d.Span!.StartLine).Distinct().Order()];
        int[] reportedGaps = [.. diagnostics.Where(d => d.Code == "SS210").Select(d => d.Span!.StartLine).Distinct().Order()];
        Assert.All(diagnostics, d => Assert.True(d.Code is "SS200" or "SS204" or "SS210", d.Message));
        Assert.True(uses.IsSubsetOf(reportedUses), $"wrong uses in lines {string.Join(", ", uses)}, reported {string.Join(", ", reportedUses)}");

        // After a join, only the first of several moves is reported.
        Assert.True(gaps.Count == 0 || reportedGaps.Length > 0, $"moves out of references in lines {string.Join(", ", gaps)} are not reported");
        return uses.SetEquals(reportedUses) && gaps.IsSupersetOf(reportedGaps);
    }

    /// <summary>Follows every path, with the exact set of moved variables and parts.</summary>
    private sealed class Paths(MirMethod method)
    {
        private readonly HashSet<int> _uses = [];
        private readonly HashSet<int> _gapsBehindReferences = [];
        private HashSet<int> _live = [];

        /// <summary>The parts that were moved, with the line of the move and the variable that has the owner.</summary>
        private Dictionary<Place, (int Line, LocalId? Holder)> _gaps = [];

        public (HashSet<int> Uses, HashSet<int> Gaps) Find()
        {
            _live = [.. Enumerable.Range(1, method.ParameterCount).Where(i => IsReleased(new LocalId(i)))];
            var visited = new HashSet<string>();
            var pending = new Stack<(int Block, HashSet<int> Live, Dictionary<Place, (int, LocalId?)> Gaps)>([(0, _live, _gaps)]);
            while (pending.TryPop(out var state))
            {
                string key = $"{state.Block}|{string.Join(',', state.Live.Order())}|{string.Join(',', state.Gaps.Select(g => $"{g.Key}:{g.Value}").Order(StringComparer.Ordinal))}";
                if (!visited.Add(key))
                {
                    continue;
                }

                (_live, _gaps) = ([.. state.Live], new(state.Gaps));
                var block = method.Blocks[state.Block];
                foreach (var statement in block.Statements)
                {
                    Visit(statement);
                }

                if (block.Terminator is MirTerminator.Call call)
                {
                    foreach (var argument in call.Arguments)
                    {
                        Visit(argument, call.Span!.StartLine);
                    }

                    if (call.Destination is { } destination)
                    {
                        Write(destination, call.Span!.StartLine);
                    }
                }

                foreach (var (i, successor) in block.Terminator.Successors.Index())
                {
                    var gaps = new Dictionary<Place, (int, LocalId?)>(_gaps);
                    if (i == 0 && block.Terminator is MirTerminator.CondBranch
                        && block.Statements is [.., MirStatement.Assign { Value: MirRvalue.IsNull { Place: { IsLocal: true, Root: var tested } } }])
                    {
                        foreach (var gap in _gaps.Where(g => g.Value.Holder == tested))
                        {
                            gaps.Remove(gap.Key);
                        }
                    }

                    pending.Push((successor.Index, [.. _live], gaps));
                }
            }

            return (_uses, _gapsBehindReferences);
        }

        private bool IsReleased(LocalId local) => method.Locals[local.Index].Type is { Kind: MirTypeKind.Struct } or { IsReleased: true };

        private void Visit(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    int line = assign.Span!.StartLine;
                    LocalId? from = assign.Value switch
                    {
                        MirRvalue.Use { Operand: MirOperand.Move move } => move.Source,
                        MirRvalue.Wrap wrap => wrap.Source,
                        MirRvalue.Unwrap unwrap => unwrap.Source,
                        _ => null,
                    };
                    Place[] held = [.. _gaps.Where(g => from is not null && g.Value.Holder == from).Select(g => g.Key)];
                    switch (assign.Value)
                    {
                        case MirRvalue.Use use:
                            Visit(use.Operand, line);
                            break;
                        case MirRvalue.Construct construct:
                            foreach (var field in construct.Fields)
                            {
                                Visit(field, line);
                            }

                            break;
                        case MirRvalue.Wrap or MirRvalue.Unwrap:
                            Move(from!.Value, line);
                            break;
                        case MirRvalue.Borrow borrow:
                            UseWhole(borrow.Place, line);
                            if (borrow is { IsExclusive: true, Place.IsLocal: true })
                            {
                                ForgetHolder(borrow.Place.Root);
                            }

                            break;
                        case MirRvalue.Take take:
                            UseWhole(take.Place, line);
                            break;
                        case MirRvalue.Share { Place: var read }:
                            Use(read, line);
                            break;
                        case MirRvalue.IsNull { Place: var read }:
                            Use(read, line);
                            break;
                        default:
                            Assert.Fail($"unexpected {assign.Value}");
                            break;
                    }

                    Write(assign.Destination, line);
                    foreach (var gap in held.Where(_gaps.ContainsKey))
                    {
                        _gaps[gap] = (_gaps[gap].Line, assign.Destination.Root);
                    }

                    if (assign.Value is MirRvalue.Take { Place: var taken })
                    {
                        Fill(taken);
                        _gaps[taken] = (line, method.Locals[assign.Destination.Root.Index].Type.IsNullable ? assign.Destination.Root : null);
                    }

                    break;
                case MirStatement.Replace replace:
                    Visit(replace.Value, replace.Span!.StartLine);
                    Write(replace.Destination, replace.Span.StartLine);
                    break;
                case MirStatement.StorageDead { Local: var dead }:
                    if (method.Locals[dead.Index].Type.IsReference)
                    {
                        _gapsBehindReferences.UnionWith(_gaps.Where(g => g.Key.Root == dead).Select(g => g.Value.Line));
                    }

                    _live.Remove(dead.Index);
                    Fill(new Place(dead));
                    ForgetHolder(dead);
                    break;
                default:
                    Assert.Fail($"unexpected {statement}");
                    break;
            }
        }

        private void Visit(MirOperand operand, int line)
        {
            if (operand is MirOperand.Copy copy)
            {
                Use(copy.Place, line);
            }
            else if (operand is MirOperand.Move move)
            {
                Move(move.Source, line);
            }
        }

        private void Move(LocalId source, int line)
        {
            UseWhole(IsReleased(source) ? new Place(source) : new Place(source).Referent(), line);
            _live.Remove(source.Index);
            Fill(new Place(source));
            ForgetHolder(source);
        }

        private void Write(Place destination, int line)
        {
            Fill(destination);
            if (!destination.IsLocal)
            {
                Use(destination, line);
            }
            else if (IsReleased(destination.Root))
            {
                _live.Add(destination.Root.Index);
                ForgetHolder(destination.Root);
            }
        }

        private void Fill(Place place)
        {
            foreach (var gap in _gaps.Keys.Where(g => g.IsWithin(place)).ToArray())
            {
                _gaps.Remove(gap);
            }
        }

        private void ForgetHolder(LocalId local)
        {
            foreach (var gap in _gaps.Where(g => g.Value.Holder == local).ToArray())
            {
                _gaps[gap.Key] = (gap.Value.Line, null);
            }
        }

        private void Use(Place place, int line)
        {
            if ((IsReleased(place.Root) && !_live.Contains(place.Root.Index)) || _gaps.Keys.Any(place.IsWithin))
            {
                _uses.Add(line);
            }
        }

        private void UseWhole(Place place, int line)
        {
            Use(place, line);
            if (_gaps.Keys.Any(g => g.IsWithin(place)))
            {
                _uses.Add(line);
            }
        }
    }

    /// <summary>
    /// <c>Node? F(Parsed a, ref Parsed r, Node? p)</c>. Every variable has a value from the start, and every temporary is used
    /// once.
    /// </summary>
    private sealed class Generator(Random random, int referenceCount)
    {
        private const string Header = "fn F(a: Parsed, r: ref Parsed, p: Node?) -> Node?";

        private const string Callees = """
            fn Choose() -> bool
              _0 = const true
              return
            fn Eat(parsed: Parsed) -> void
              storage_dead _1
              return
            fn EatLink(link: Link) -> void
              storage_dead _1
              return
            fn EatNode(node: Node?) -> void
              storage_dead _1
              return
            fn Length(text: str?) -> i32
              _2: bool
              _2 = is_null _1
              _0 = const 1
              storage_dead _1
              return
            fn LengthAndEat(text: str?, parsed: Parsed) -> i32
              _3: bool
              _3 = is_null _1
              _0 = const 1
              storage_dead _2
              storage_dead _1
              return
            fn Change(parsed: ref Parsed) -> void
              storage_dead _1
              return
            fn ChangeLink(link: ref Link) -> void
              storage_dead _1
              return
            fn ChangeNode(node: ref Node?) -> void
              storage_dead _1
              return
            fn Look(parsed: in Parsed) -> void
              storage_dead _1
              return
            fn LookLink(link: in Link) -> void
              storage_dead _1
              return
            fn LookNode(node: in Node?) -> void
              storage_dead _1
              return
            fn Main() -> i32
              _0 = const 0
              return
            """;

        private static readonly (string Place, string Type)[] Roots =
            [("_1", "Parsed"), ("_1", "Parsed"), ("*_2", "Parsed"), ("_3", "Node?"), ("_6", "Parsed"), ("_7", "Link"), ("_8", "Link"), ("_9", "Node?"), ("_10", "Node?")];

        private readonly List<string> _locals = ["bool c", "i32 n", "Parsed b", "Link l", "Link m", "Node? h", "Node? i", "str? t"];
        private readonly List<string> _statements = [];
        private int _number = 10;

        public string Generate()
        {
            var references = new List<(string Type, bool IsExclusive, string Borrow)>();
            for (int i = 0; i < referenceCount; i++)
            {
                var (place, type) = i > 0 && random.Next(3) == 0
                    ? AnyPart($"*_{FirstReference}", references[0].Type)
                    : AnyPart();
                bool isExclusive = (!place.StartsWith($"*_{FirstReference}", StringComparison.Ordinal) || references[0].IsExclusive) && random.Next(3) > 0;
                references.Add((type, isExclusive, $"_{FirstReference + i} = borrow {(isExclusive ? "exclusive" : "shared")} {place}"));
                _locals.Add($"{(isExclusive ? "ref" : "in")} {type} r{i}");
            }

            int blockCount = random.Next(1, 7);
            var bodies = new List<string[]>[blockCount];
            for (int i = 0; i < blockCount; i++)
            {
                bodies[i] = [];
                for (int n = random.Next(4); n > 0; n--)
                {
                    var (place, type) = AnyPart();
                    Access(place, type, canWrite: true);
                    bodies[i].Add(TakeStatements());
                }
            }

            List<string[]>? parent = null;
            foreach (var (i, reference) in references.Index())
            {
                // What is borrowed through the first reference comes after it.
                bool isDerived = reference.Borrow.Contains($"*_{FirstReference}", StringComparison.Ordinal);
                var home = isDerived ? parent! : bodies[random.Next(blockCount)];
                int start = random.Next(isDerived ? home.FindIndex(s => s[0] == references[0].Borrow) + 1 : 0, home.Count + 1);
                parent ??= home;
                home.Insert(start, [reference.Borrow]);
                if (!isDerived && random.Next(2) == 0)
                {
                    // Something around the borrowed place, while the reference needs it.
                    string borrowed = Regex.Match(reference.Borrow, @"\*?_\d+$|\*?_\d+(?=[.!])").Value;
                    var (near, nearType) = AnyPart(borrowed, Roots.First(p => p.Place == borrowed).Type);
                    Access(near, nearType, canWrite: true);
                    home.Insert(++start, TakeStatements());
                }

                for (int n = random.Next(1, 3); n > 0; n--)
                {
                    string name = $"_{FirstReference + i}";
                    var (place, type) = AnyPart($"*{name}", reference.Type);
                    Access(place, type, reference.IsExclusive);
                    start = random.Next(start + 1, home.Count + 1);
                    home.Insert(start, TakeStatements());
                }
            }

            Emit("_4 = const true");
            Emit("_5 = const 1");
            New("_6", "Parsed");
            New("_7", "Link");
            New("_8", "Link");
            New("_9", "Node?");
            New("_10", "Node?");
            New("_11", "str?");
            bodies[0].Insert(0, TakeStatements());

            // The labels are written once the calls have split the blocks.
            var blocks = new List<(List<string> Lines, string Terminator)>();
            var starts = new int[blockCount];
            for (int i = 0; i < blockCount; i++)
            {
                starts[i] = blocks.Count;
                string terminator = Terminator(blockCount, bodies[i]);
                var lines = new List<string>();
                foreach (string statement in bodies[i].SelectMany(s => s))
                {
                    if (statement.Contains("call ", StringComparison.Ordinal))
                    {
                        blocks.Add((lines, $"{statement} then next"));
                        lines = [];
                    }
                    else
                    {
                        lines.Add(statement);
                    }
                }

                blocks.Add((lines, terminator));
            }

            string text = string.Join("\n  ", KeepReachable(blocks, starts).SelectMany(b => b.Lines.Append(b.Terminator)));
            return $"{Header}\n  {string.Join("\n  ", _locals.Select((l, i) => $"_{i + 4}: {l}"))}\n  {text}\n{Callees}";
        }

        /// <summary>The blocks that can be reached, with labels that name them. The generator writes <c>bb{n}</c> for its n-th body.</summary>
        private static IEnumerable<(List<string> Lines, string Terminator)> KeepReachable(List<(List<string> Lines, string Terminator)> blocks, int[] starts)
        {
            int[] Targets(int block) => blocks[block].Terminator.EndsWith("then next", StringComparison.Ordinal)
                ? [block + 1]
                : [.. Regex.Matches(blocks[block].Terminator, @"bb(\d+)").Select(m => starts[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)])];
            var reachable = new SortedSet<int> { 0 };
            var pending = new Stack<int>([0]);
            while (pending.TryPop(out int next))
            {
                foreach (int target in Targets(next).Where(reachable.Add))
                {
                    pending.Push(target);
                }
            }

            int[] kept = [.. reachable];
            return kept.Select(b => (blocks[b].Lines, Regex.Replace(
                blocks[b].Terminator,
                @"bb(\d+)",
                m => $"bb{Array.IndexOf(kept, starts[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)])}")));
        }

        private string Terminator(int blockCount, List<string[]> body)
        {
            int kind = random.Next(6);
            if (blockCount == 1 || kind == 0)
            {
                string result = New(null, "Node?");
                Emit($"_0 = move {result}");
                foreach (int local in (int[])[11, 10, 9, 8, 7, 6, 3, 2, 1])
                {
                    Emit($"storage_dead _{local}");
                }

                body.Add(TakeStatements());
                return "return";
            }

            string AnyBlock() => $"bb{random.Next(1, blockCount)}";
            if (kind == 1)
            {
                return $"goto {AnyBlock()}";
            }

            var (place, type) = AnyPart();
            if (kind > 3 && type == "Node?")
            {
                body.Add([$"_4 = is_null {(random.Next(3) == 0 ? "_9" : place)}"]);
            }
            else
            {
                body.Add(["_4 = call Choose []"]);
            }

            return $"branch copy _4 ? {AnyBlock()} : {AnyBlock()}";
        }

        private void Emit(string statement) => _statements.Add(statement);

        private string[] TakeStatements()
        {
            string[] statements = [.. _statements];
            _statements.Clear();
            return statements;
        }

        private string Temporary(string type)
        {
            _locals.Add(type);
            return $"_{_locals.Count + 3}";
        }

        private (string Place, string Type) AnyPart()
        {
            var (root, type) = Roots[random.Next(Roots.Length)];
            return AnyPart(root, type);
        }

        private (string Place, string Type) AnyPart(string place, string type)
        {
            while (type is not ("i32" or "str?") && random.Next(4) > 0)
            {
                if (type == "Node?")
                {
                    place += random.Next(4) > 0 ? "!!" : "!";
                }

                string[] fields = Fields[type.TrimEnd('?')];
                int field = random.Next(fields.Length);
                (place, type) = ($"{place}.{field}", fields[field]);
            }

            return (place, type);
        }

        /// <summary>Stores a new value in a local, or in a new temporary.</summary>
        private string New(string? local, string type, int depth = 0)
        {
            local ??= Temporary(type);
            if (type == "str?")
            {
                string text = Temporary("str");
                Emit($"{text} = const \"s{++_number}\"");
                Emit($"{local} = wrap {text}");
            }
            else if (type is "Link" or "Parsed" && random.Next(4) == 0)
            {
                Emit($"{local} = zero {type}");
            }
            else if (type == "Node?" && random.Next(4) <= depth)
            {
                Emit($"{local} = null Node?");
            }
            else
            {
                string[] parts = [.. Fields[type.TrimEnd('?')].Select(f => f == "i32" ? $"const {++_number}" : $"move {New(null, f, depth + 1)}")];
                string target = type == "Node?" ? Temporary("Node") : local;
                Emit($"{target} = new {type.TrimEnd('?')}({string.Join(", ", parts)})");
                if (type == "Node?")
                {
                    Emit($"{local} = wrap {target}");
                }
            }

            return local;
        }

        private void Store(string place, string value) =>
            Emit(place.TrimStart('_').All(char.IsAsciiDigit) ? $"{place} = move {value}" : $"replace {place} = move {value}");

        private void Access(string place, string type, bool canWrite)
        {
            bool isWrite = canWrite && random.Next(2) == 0;
            bool isLocal = place.TrimStart('_').All(char.IsAsciiDigit);
            switch (type)
            {
                case "i32":
                    Emit(isWrite ? $"{place} = const {++_number}" : $"_5 = copy {place}");
                    return;
                case "str?" when !isWrite:
                    string text = Temporary("str?");
                    Emit($"{text} = share {place}");
                    Emit(random.Next(4) switch
                    {
                        0 => $"_11 = move {text}",
                        1 => $"_5 = call LengthAndEat [move {text}, move {AnyVariable("Parsed")}]",
                        _ => $"_5 = call Length [move {text}]",
                    });
                    return;
            }

            string suffix = type switch { "Parsed" => "", "Link" => "Link", _ => "Node" };
            if (isWrite)
            {
                Store(place, type == "str?" || random.Next(3) > 0 ? New(null, type) : AnyVariable(type));
            }
            else if (canWrite && random.Next(3) > 0)
            {
                string value = Temporary(type);
                Emit($"{value} = {(isLocal ? "move" : "take")} {place}");
                int next = random.Next(6);
                if (next == 0)
                {
                    Emit($"call Eat{suffix} [move {value}]");
                }
                else if (next == 1)
                {
                    Store(place, value);
                    return;
                }
                else
                {
                    Store(AnyVariable(type), value);
                }

                if (random.Next(3) > 0)
                {
                    Store(place, New(null, type));
                }
            }
            else if (type == "Node?" && random.Next(2) == 0)
            {
                Emit($"_4 = is_null {place}");
            }
            else
            {
                bool isExclusive = canWrite && random.Next(2) == 0;
                string reference = Temporary($"{(isExclusive ? "ref" : "in")} {type}");
                Emit($"{reference} = borrow {(isExclusive ? "exclusive" : "shared")} {place}");
                Emit($"call {(isExclusive ? "Change" : "Look")}{suffix} [move {reference}]");
            }
        }

        private string AnyVariable(string type)
        {
            string[] variables = type switch { "Parsed" => ["_1", "_6"], "Link" => ["_7", "_8"], _ => ["_3", "_9", "_10"] };
            return variables[random.Next(variables.Length)];
        }
    }

    /// <summary>One variable, field, or place that the caller lends. Null while it has no value.</summary>
    private sealed class Cell(object? value = null)
    {
        public object? Value { get; set; } = value;
    }

    private sealed record Null
    {
        public static readonly Null Instance = new();
    }

    private sealed class Node(int id, Cell[] fields)
    {
        public int Id { get; } = id;

        public Cell[] Fields { get; } = fields;

        public bool IsFreed { get; set; }
    }

    private sealed class Struct(ClassId type, Cell[] fields)
    {
        public ClassId Type { get; } = type;

        public Cell[] Fields { get; } = fields;
    }

    private sealed class Text(string value)
    {
        public string Value { get; } = value;

        public int Shares { get; set; } = 1;
    }

    private sealed record Reference(Cell Target, bool IsExclusive, Reference? Parent);

    private sealed class FailureException : Exception;

    /// <summary>
    /// Runs a method. Native code moves: a variable has no value afterwards, and a part has null or zero. C# copies the struct or
    /// the reference to the object, and never frees anything.
    /// </summary>
    private sealed class Machine
    {
        public const int MaxEvents = 40;

        private readonly MirMethod _method;
        private readonly MirProgram _program;
        private readonly bool _isNative;
        private readonly bool _isProven;
        private readonly Random _random;
        private readonly Cell[] _locals;
        private readonly Cell _callers;
        private readonly List<string> _events = [];

        /// <summary>Objects and strings that are not freed yet.</summary>
        private int _existing;
        private int _nextId;

        public Machine(MirProgram program, bool isNative, bool isProven, int seed)
        {
            _program = program;
            _method = program.Methods[0];
            _isNative = isNative;
            _isProven = isProven;
            _random = new Random(seed);
            _locals = [.. _method.Locals.Select(_ => new Cell())];
            _locals[1].Value = Random(_method.Locals[1].Type, 0);
            _callers = new Cell(Random(_method.Locals[1].Type, 0));
            _locals[2].Value = new Reference(_callers, IsExclusive: true, null);
            _locals[3].Value = Random(_method.Locals[3].Type, 0);
        }

        /// <summary>What a caller, the called methods and the reads of the method see.</summary>
        public string[] Run()
        {
            try
            {
                int block = 0;
                for (int steps = 0; steps < 3_000 && _events.Count < MaxEvents; steps++)
                {
                    foreach (var statement in _method.Blocks[block].Statements)
                    {
                        Execute(statement);
                    }

                    switch (_method.Blocks[block].Terminator)
                    {
                        case MirTerminator.Goto jump:
                            block = jump.Target.Index;
                            break;
                        case MirTerminator.CondBranch { Condition: MirOperand.Copy condition } branch:
                            block = ((bool)Read(condition.Place)! ? branch.IfTrue : branch.IfFalse).Index;
                            break;
                        case MirTerminator.Call call:
                            Call(call);
                            block = call.Next.Index;
                            break;
                        case MirTerminator.Return:
                            End();
                            return [.. _events];
                        default:
                            Assert.Fail("unexpected end of a block");
                            break;
                    }
                }

                return [.. _events, .. Enumerable.Repeat("endless", Math.Max(0, MaxEvents - _events.Count))];
            }
            catch (FailureException)
            {
                return [.. _events, "null reference"];
            }
        }

        private void End()
        {
            _events.Add($"returns {Show(_locals[0].Value)}, caller has {Show(_callers.Value)}");
            if (!_isNative)
            {
                return;
            }

            Release(_locals[0].Value);
            _locals[0].Value = null;
            foreach (var (i, local) in _locals.Index().Where(l => l.Index != 2))
            {
                Assert.False(local.Value is Node or Struct or Text or Null or Reference, $"_{i} still has a value at the end");
            }

            Release(_callers.Value);
            Assert.Equal(0, _existing);
        }

        private void Call(MirTerminator.Call call)
        {
            string name = _program.Methods[call.Callee.Index].Name.TrimEnd('(', ')');
            object?[] arguments = [.. call.Arguments.Select(Evaluate)];
            object? result = name == "Choose" ? _random.Next(2) == 0 : 1;
            _events.Add($"{name} {string.Join(", ", arguments.Select(a => Show(a is Reference reference ? reference.Target.Value : a)))}: {result}");
            foreach (object? argument in arguments.Reverse())
            {
                if (argument is not Reference reference)
                {
                    Release(argument);
                }
                else if (name.StartsWith("Change", StringComparison.Ordinal) && _random.Next(2) == 0)
                {
                    object? previous = reference.Target.Value;
                    reference.Target.Value = Random(_program.Methods[call.Callee.Index].Locals[1].Type.Referent, 0);
                    Release(previous);
                }
            }

            if (call.Destination is { } destination)
            {
                Access(destination, isWrite: true).Value = result;
            }
        }

        private void Execute(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    object? value = Evaluate(assign.Value);
                    var target = Access(assign.Destination, isWrite: true);
                    Assert.False(
                        _isNative && assign.Destination.IsLocal && target.Value is Node or Struct or Text or Null,
                        $"{assign.Destination} gets a value while it has one");
                    target.Value = value;
                    if (assign.Value is MirRvalue.Use { Operand: MirOperand.Copy } or MirRvalue.IsNull)
                    {
                        _events.Add($"{value}");
                    }

                    break;
                case MirStatement.Replace replace:
                    object? stored = Evaluate(replace.Value);
                    var place = Access(replace.Destination, isWrite: true);
                    object? previous = place.Value;
                    Assert.NotNull(previous);
                    place.Value = stored;
                    Release(previous);
                    break;
                case MirStatement.Drop drop:
                    var dropped = Access(new Place(drop.Owner), isWrite: true);
                    Assert.True(dropped.Value is not null, $"{drop.Owner} is dropped without a value");
                    Release(dropped.Value);
                    dropped.Value = null;
                    break;
                case MirStatement.StorageDead dead:
                    Assert.True(!_isNative || _locals[dead.Local.Index].Value is Reference, $"{dead.Local} is no reference");
                    if (_locals[dead.Local.Index].Value is Reference)
                    {
                        _locals[dead.Local.Index].Value = null;
                    }

                    break;
                default:
                    Assert.Fail($"unexpected {statement}");
                    break;
            }
        }

        private object? Evaluate(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return Evaluate(use.Operand);
                case MirRvalue.Wrap wrap:
                    return Evaluate(new MirOperand.Move(wrap.Source));
                case MirRvalue.Construct construct:
                    Cell[] fields = [.. construct.Fields.Select(f => new Cell(Evaluate(f)))];
                    return _program.Classes[construct.Class.Index].IsStruct ? new Struct(construct.Class, fields) : NewNode(fields);
                case MirRvalue.Share share:
                    object? shared = Read(share.Place);
                    if (shared is Text text)
                    {
                        text.Shares++;
                    }

                    return shared;
                case MirRvalue.IsNull test:
                    return Read(test.Place) is Null;
                case MirRvalue.Take take:
                    var cell = Access(take.Place, isWrite: true);
                    object? taken = Leave(cell);
                    if (_isNative)
                    {
                        cell.Value = taken is Struct { Type: var type } ? Zero(MirType.Struct(type)) : Null.Instance;
                    }

                    return taken;
                case MirRvalue.Borrow borrow:
                    var target = Access(borrow.Place, borrow.IsExclusive);
                    Assert.NotNull(target.Value);
                    return new Reference(target, borrow.IsExclusive, borrow.Place.IsReferent ? (Reference)_locals[borrow.Place.Root.Index].Value! : null);
                default:
                    Assert.Fail($"unexpected {value}");
                    return null;
            }
        }

        private object? Evaluate(MirOperand operand)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    return Read(copy.Place);
                case MirOperand.Move { Source: var source } when _locals[source.Index].Value is Reference reference:
                    _locals[source.Index].Value = null;
                    return reference;
                case MirOperand.Move move:
                    return Leave(Access(new Place(move.Source), isWrite: true));
                case MirOperand.ConstInteger number:
                    return (int)number.Value;
                case MirOperand.ConstBool truth:
                    return truth.Value;
                case MirOperand.ConstString text:
                    _existing++;
                    return new Text(text.Value);
                case MirOperand.ConstNull:
                    return Null.Instance;
                case MirOperand.ConstZero zero:
                    return Zero(zero.Type);
                default:
                    Assert.Fail($"unexpected {operand}");
                    return null;
            }
        }

        /// <summary>The value for its next place. In native code, nothing stays, also not in the fields of a struct.</summary>
        private object? Leave(Cell cell)
        {
            object? value = cell.Value;
            Assert.True(value is not null, "a value is moved twice");
            cell.Value = _isNative ? null : value;
            return value is Struct moved ? new Struct(moved.Type, [.. moved.Fields.Select(f => new Cell(Leave(f)))]) : value;
        }

        private object? Read(Place place)
        {
            object? value = Access(place, isWrite: false).Value;
            Assert.True(value is not null, $"{place} has no value");
            return value;
        }

        private Cell Access(Place place, bool isWrite)
        {
            var cell = _locals[place.Root.Index];
            Reference? through = null;
            foreach (var projection in place.Path)
            {
                switch (projection)
                {
                    case MirProjection.Referent:
                        through = Assert.IsType<Reference>(cell.Value);
                        cell = through.Target;
                        break;
                    case MirProjection.NonNull claim:
                        Assert.True(cell.Value is not Null || claim.IsAsserted || !_isProven, $"null in {place} is proven to be an object");
                        if (cell.Value is Null)
                        {
                            throw new FailureException();
                        }

                        break;
                    case MirProjection.Field field:
                        Assert.True(cell.Value is Struct or Node { IsFreed: false }, $"{place} is in something that is gone");
                        cell = (cell.Value is Struct whole ? whole.Fields : ((Node)cell.Value!).Fields)[field.Id.Index];
                        break;
                }
            }

            // Only the native run must respect loans: in C#, references that the source no longer uses can still be there.
            if (_isNative)
            {
                RequireNoLoan(cell, through, isWrite, place);
            }

            return cell;
        }

        private void RequireNoLoan(Cell cell, Reference? through, bool isWrite, Place place)
        {
            Reference[] others = [.. _locals.Skip(4).Select(l => l.Value).OfType<Reference>().Where(r => (isWrite || r.IsExclusive) && !IsOnTheWay(r))];
            if (others.Length > 0)
            {
                var accessed = Region(cell).ToHashSet();
                Assert.DoesNotContain(others, r => Region(r.Target).Any(accessed.Contains));
                Assert.All(others, r => Assert.True(r.Target.Value is not null, $"{place} is used while a reference has lost its place"));
            }

            bool IsOnTheWay(Reference other)
            {
                for (var reference = through; reference is not null; reference = reference.Parent)
                {
                    if (ReferenceEquals(reference, other))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private static IEnumerable<Cell> Region(Cell cell) => (cell.Value switch
        {
            Struct whole => whole.Fields,
            Node node => node.Fields,
            _ => [],
        }).SelectMany(Region).Prepend(cell);

        private void Release(object? value)
        {
            if (!_isNative)
            {
                return;
            }

            switch (value)
            {
                case Node node:
                    Assert.False(node.IsFreed, "an object is freed twice");
                    node.IsFreed = true;
                    _existing--;
                    ReleaseAll(node.Fields);
                    break;
                case Struct whole:
                    ReleaseAll(whole.Fields);
                    break;
                case Text text:
                    Assert.True(text.Shares > 0, "a string is freed twice");
                    text.Shares--;
                    _existing -= text.Shares == 0 ? 1 : 0;
                    break;
            }

            void ReleaseAll(Cell[] fields)
            {
                foreach (var field in fields)
                {
                    Release(field.Value);
                    field.Value = null;
                }
            }
        }

        private Node NewNode(Cell[] fields)
        {
            _existing++;
            return new Node(_nextId++, fields);
        }

        private object Zero(MirType type) => type.Kind switch
        {
            MirTypeKind.Struct => new Struct(type.Class, [.. _program.Classes[type.Class.Index].Fields.Select(f => new Cell(Zero(f.Type)))]),
            MirTypeKind.Nullable => Null.Instance,
            _ => 0,
        };

        private object Random(MirType type, int depth)
        {
            if (type.Kind == MirTypeKind.Int32)
            {
                return _random.Next(1, 1_000);
            }

            if (type.IsNullable && _random.Next(4) <= depth)
            {
                return Null.Instance;
            }

            if (type.IsText)
            {
                _existing++;
                return new Text($"r{_random.Next(1_000)}");
            }

            Cell[] fields = [.. _program.Classes[(type.Element ?? type).Class.Index].Fields.Select(f => new Cell(Random(f.Type, depth + 1)))];
            return type.IsNullable ? NewNode(fields) : new Struct(type.Class, fields);
        }

        private static string Show(object? value) => value switch
        {
            Null => "null",
            Text text => $"\"{text.Value}\"",
            Struct whole => $"{{{string.Join(", ", whole.Fields.Select(f => Show(f.Value)))}}}",
            Node node => $"#{node.Id}{(node.IsFreed ? " freed" : "")}{{{string.Join(", ", node.Fields.Select(f => Show(f.Value)))}}}",
            null => "nothing",
            _ => $"{value}",
        };
    }
}

/// <summary>
/// Reads MIR in the notation of <see cref="MirPrinter"/>, with a shorter form for the variables. Each statement of a method has
/// the number of its line as its source; the lines before the first one are not counted, nor are labels.
/// </summary>
internal static partial class MirText
{
    public static ImmutableArray<MirClass> Classes(string text)
    {
        var declarations = ClassPattern().Matches(text).Select((m, i) => (Id: new ClassId(i), Match: m)).ToArray();
        var known = declarations.ToDictionary(
            d => d.Match.Groups["name"].Value,
            d => d.Match.Groups["kind"].Value == "struct" ? MirType.Struct(d.Id) : MirType.Owner(d.Id));
        return
        [
            .. declarations.Select(d => new MirClass(
                d.Id,
                d.Match.Groups["name"].Value,
                [.. d.Match.Groups["fields"].Value.Split(',').Select(f => f.Split(':')).Where(f => f.Length > 1).Select(f => new MirField(f[0].Trim(), Type(f[1].Trim(), known)))],
                IsStruct: d.Match.Groups["kind"].Value == "struct",
                Implementers: d.Match.Groups["kind"].Value == "interface" ? [.. d.Match.Groups["fields"].Value.Split(", ").Select(f => known[f.Trim()].Class)] : null)),
        ];
    }

    public static MirProgram Parse(ImmutableArray<MirClass> classes, string text)
    {
        var known = classes.ToDictionary(c => c.Name, c => c.IsStruct ? MirType.Struct(c.Id) : MirType.Owner(c.Id));
        string[] methods = [.. text.ReplaceLineEndings("\n").Split("fn ", StringSplitOptions.RemoveEmptyEntries)];
        var ids = methods.Select((m, i) => (Name: m[..m.IndexOf('(', StringComparison.Ordinal)], Id: new MethodId(i))).ToDictionary(m => m.Name, m => m.Id);
        return new MirProgram(classes, [.. methods.Select((m, i) => new Reader(classes, known, ids).Method(new MethodId(i), m))], new MethodId(methods.Length - 1));
    }

    private static MirType Type(string text, Dictionary<string, MirType> known) => text switch
    {
        ['l', 'e', 'n', 't', ' ', .. var reference] => Type(reference, known) with { IsLent = true },
        ['r', 'e', 'f', ' ', .. var referent] => MirType.Reference(Type(referent, known), isExclusive: true),
        ['i', 'n', ' ', .. var referent] => MirType.Reference(Type(referent, known), isExclusive: false),
        [.. var element, '?'] => MirType.Nullable(Type(element, known)),
        "void" => MirType.Void,
        "bool" => MirType.Bool,
        "i32" => MirType.Int32,
        "str" => MirType.String,
        "hold" => MirType.Hold,
        _ => known[text],
    };

    private sealed class Reader(ImmutableArray<MirClass> classes, Dictionary<string, MirType> types, Dictionary<string, MethodId> methods)
    {
        private int _line;

        public MirMethod Method(MethodId id, string text)
        {
            string[] lines = [.. text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];
            var signature = SignaturePattern().Match(lines[0]);
            Assert.True(signature.Success, lines[0]);
            var returned = Type(signature.Groups["result"].Value);
            string[] parameters = signature.Groups["parameters"].Value.Split(", ", StringSplitOptions.RemoveEmptyEntries);
            var locals = new List<MirLocal> { new(LocalId.Return, returned, MirLocalKind.Return, null) };
            foreach (string[] parameter in parameters.Select(p => p.Split(": ")))
            {
                locals.Add(new MirLocal(new LocalId(locals.Count), Type(parameter[1]), MirLocalKind.Parameter, parameter[0]));
            }

            int next = 1;
            for (; LocalPattern().Match(lines[next]) is { Success: true } declared; next++)
            {
                Assert.Equal(locals.Count, int.Parse(declared.Groups["id"].Value, CultureInfo.InvariantCulture));
                string? name = declared.Groups["name"] is { Success: true, Value: var given } ? given : null;
                locals.Add(new MirLocal(new LocalId(locals.Count), Type(declared.Groups["type"].Value), name is null ? MirLocalKind.Temporary : MirLocalKind.User, name));
            }

            var blocks = ImmutableArray.CreateBuilder<MirBlock>();
            var statements = ImmutableArray.CreateBuilder<MirStatement>();
            foreach (string line in lines.Skip(next).Where(l => !l.EndsWith(':')))
            {
                _line++;
                if (Terminator(line, blocks.Count + 1) is { } terminator)
                {
                    blocks.Add(new MirBlock(statements.ToImmutable(), terminator));
                    statements.Clear();
                }
                else
                {
                    statements.Add(Statement(line));
                }
            }

            return new MirMethod(id, $"{signature.Groups["name"].Value}()", returned, parameters.Length, [.. locals], blocks.ToImmutable());
        }

        private MirType Type(string text) => MirText.Type(text, types);

        private SourceSpan Span => new("p.cs", _line, 1, _line, 2);

        /// <param name="following">The number of the block after this one.</param>
        private MirTerminator? Terminator(string line, int following)
        {
            if (line == "return")
            {
                return new MirTerminator.Return();
            }

            if (line == "fail")
            {
                return new MirTerminator.Fail(MirFailure.InvalidArgument);
            }

            if (GotoPattern().Match(line) is { Success: true } jump)
            {
                return new MirTerminator.Goto(Block(jump.Groups[1]));
            }

            if (BranchPattern().Match(line) is { Success: true } branch)
            {
                return new MirTerminator.CondBranch(Operand(branch.Groups[1].Value), Block(branch.Groups[2]), Block(branch.Groups[3]));
            }

            return CallPattern().Match(line) is { Success: true } call
                ? new MirTerminator.Call(
                    methods[call.Groups["name"].Value],
                    Operands(call.Groups["arguments"].Value),
                    call.Groups["result"].Success ? Place(call.Groups["result"].Value) : null,
                    call.Groups["next"].Success ? Block(call.Groups["next"]) : new BlockId(following),
                    Span)
                : null;

            static BlockId Block(Group group) => new(int.Parse(group.Value, CultureInfo.InvariantCulture));
        }

        private MirStatement Statement(string line)
        {
            string[] words = line.Split(' ', 2);
            string[] sides = line.Split(" = ", 2);
            return words[0] switch
            {
                "storage_dead" => new MirStatement.StorageDead(Local(words[1])),
                "drop" => new MirStatement.Drop(Local(words[1])),
                "check" => new MirStatement.Check(Place(words[1]), Span),
                "replace" => new MirStatement.Replace(Place(sides[0].Split(' ')[1]), Operand(sides[1]), Span),
                "rebind" => new MirStatement.Rebind(Local(sides[0].Split(' ')[1]), Place(sides[1]), Span),
                _ => new MirStatement.Assign(Place(sides[0]), Value(sides[1]), Span),
            };
        }

        private MirRvalue Value(string text)
        {
            string[] words = text.Split(' ');
            return words[0] switch
            {
                "take" => new MirRvalue.Take(Place(words[1])),
                "share" => new MirRvalue.Share(Place(words[1])),
                "hold" => new MirRvalue.Hold(Place(words[1])),
                "is_null" => new MirRvalue.IsNull(Place(words[1])),
                "wrap" => new MirRvalue.Wrap(Local(words[1])),
                "unwrap" => new MirRvalue.Unwrap(Local(words[^1]), IsTrusted: words[1] == "trusted"),
                "lend" => new MirRvalue.Borrow(Place(words[2]), IsExclusive: words[1] == "exclusive", IsLent: true, Interface: words is [.., "as", var seen] ? types[seen].Class : null),
                "is" => new MirRvalue.IsClass(Place(words[2]), types[words[1]].Class),
                "upcast" => new MirRvalue.Upcast(Local(words[1]), types[words[3]].Class),
                "downcast" => new MirRvalue.Downcast(Local(words[1]), types[words[3]].Class),
                ['E', 'q', 'u', 'a', 'l', '(', ..] when Operands(text["Equal(".Length..^1]) is [var left, var right] => new MirRvalue.Binary(MirBinaryOperator.Equal, left, right),
                "borrow" => new MirRvalue.Borrow(Place(words[2]), IsExclusive: words[1] == "exclusive", IsWidened: words is [.., "as", "nullable"]),
                "new" => NewPattern().Match(text) is { Success: true } created
                    ? new MirRvalue.Construct(classes.Single(c => c.Name == created.Groups[1].Value).Id, Operands(created.Groups[2].Value))
                    : throw new FormatException(text),
                _ => new MirRvalue.Use(Operand(text)),
            };
        }

        private ImmutableArray<MirOperand> Operands(string text) => [.. text.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(Operand)];

        private MirOperand Operand(string text)
        {
            string[] words = text.Split(' ', 2);
            return (words[0], words[1]) switch
            {
                ("copy", var place) => new MirOperand.Copy(Place(place)),
                ("move", var local) => new MirOperand.Move(Local(local)),
                ("zero", var type) => new MirOperand.ConstZero(Type(type)),
                ("null", var type) => new MirOperand.ConstNull(Type(type)),
                ("const", ['"', .. var characters, '"']) => new MirOperand.ConstString(characters),
                ("const", "true" or "false") => new MirOperand.ConstBool(words[1] == "true"),
                ("const", var number) => MirOperand.ConstInt32(int.Parse(number, CultureInfo.InvariantCulture)),
                _ => throw new FormatException(text),
            };
        }

        private static LocalId Local(string text) => Place(text) is { IsLocal: true, Root: var local } ? local : throw new FormatException(text);

        private static Place Place(string text)
        {
            var match = PlacePattern().Match(text);
            if (!match.Success)
            {
                throw new FormatException(text);
            }

            var place = new Place(new LocalId(int.Parse(match.Groups["root"].Value, CultureInfo.InvariantCulture)));
            place = match.Groups["referent"].Success ? place.Referent() : place;
            return match.Groups["step"].Captures.Aggregate(place, (p, step) => step.Value.StartsWith(".as", StringComparison.Ordinal)
                ? p.As(new ClassId(int.Parse(step.Value[3..], CultureInfo.InvariantCulture)))
                : step.Value[0] == '!'
                ? p.NonNull(isAsserted: step.Value == "!!", isTrusted: step.Value == "!trusted")
                : p.Field(new FieldId(int.Parse(step.Value[1..], CultureInfo.InvariantCulture))));
        }
    }

    [GeneratedRegex(@"(?<kind>class|struct|interface) (?<name>\w+) \{ (?<fields>[^}]*) \}")]
    private static partial Regex ClassPattern();

    [GeneratedRegex(@"^(?<name>\w+)\((?<parameters>.*)\) -> (?<result>.+)$")]
    private static partial Regex SignaturePattern();

    [GeneratedRegex(@"^_(?<id>\d+): (?<type>((lent )?(ref|in) )?\w+\??)( (?<name>\w+))?$")]
    private static partial Regex LocalPattern();

    [GeneratedRegex(@"^goto bb(\d+)$")]
    private static partial Regex GotoPattern();

    [GeneratedRegex(@"^branch (.+) \? bb(\d+) : bb(\d+)$")]
    private static partial Regex BranchPattern();

    [GeneratedRegex(@"^((?<result>\S+) = )?call (?<name>\w+) \[(?<arguments>.*)\] then (bb(?<next>\d+)|next)$")]
    private static partial Regex CallPattern();

    [GeneratedRegex(@"^new (\w+)\((.*)\)$")]
    private static partial Regex NewPattern();

    [GeneratedRegex(@"^(?<referent>\*)?_(?<root>\d+)(?<step>\.as\d+|\.\d+|!!|!trusted|!)*$")]
    private static partial Regex PlacePattern();
}
