using System.Collections.Immutable;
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
        struct R { Tag: i32, Good: Good, Bad: Bad, Node: Node? }
        """);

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
}
