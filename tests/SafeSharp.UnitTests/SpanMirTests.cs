using System.Collections.Immutable;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Hand-built MIR with spans, see ADR-0050: Main with an array of ints <c>_1</c>, an int <c>_2</c>, exclusive spans <c>_3</c> to <c>_5</c>, a
/// shared span <c>_6</c>, a string <c>_7</c> and a span of its characters <c>_8</c>.
/// </summary>
public class SpanMirTests
{
    private static readonly MirType Exclusive = MirType.Span(MirType.Int32, isExclusive: true);
    private static readonly MirType Shared = MirType.Span(MirType.Int32, isExclusive: false);
    private static readonly MirOperand One = MirOperand.ConstInt32(1);
    private static readonly MirStatement NewArray = Assign(1, new MirRvalue.AllocateArray(MirType.Int32, One));
    private static readonly MirStatement Zero = Assign(0, new MirRvalue.Use(MirOperand.ConstInt32(0)));

    private static MirStatement Assign(int local, MirRvalue value) => new MirStatement.Assign(new Place(new LocalId(local)), value);

    private static Place Behind(int local) => new Place(new LocalId(local)).Referent();

    private static MirStatement Range(int span, Place source, bool isExclusive = true, MirOperand? start = null, MirOperand? length = null) =>
        Assign(span, new MirRvalue.BorrowRange(source, start, length, isExclusive));

    private static MirStatement Split(int first, int second, Place source, MirOperand? position = null) =>
        new MirStatement.Split(new LocalId(first), new LocalId(second), source, position ?? One);

    private static MirStatement End(int local) => new MirStatement.StorageDead(new LocalId(local));

    private static MirStatement Drop(int local) => new MirStatement.Drop(new LocalId(local));

    private static MirBlock Jump(int target, params MirStatement[] statements) => new([.. statements], new MirTerminator.Goto(new BlockId(target)));

    private static MirBlock Return(params MirStatement[] statements) => new([.. statements], new MirTerminator.Return());

    private static MirProgram Program(params MirBlock[] blocks) => new(
        [],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [
                    .. new[] { MirType.Int32, MirType.Array(MirType.Int32), MirType.Int32, Exclusive, Exclusive, Exclusive, Shared, MirType.String, MirType.Span(MirType.Char, isExclusive: false) }
                        .Select((t, i) => new MirLocal(new LocalId(i), t, i == 0 ? MirLocalKind.Return : MirLocalKind.User, i == 0 ? null : $"v{i}")),
                ],
                [.. blocks]),
        ],
        new MethodId(0));

    private static void Expect(string? error, params MirBlock[] blocks)
    {
        var program = Program(blocks);
        MirVerifier.TryVerify(program, out _, out var errors);
        if (error is null)
        {
            Assert.Empty(errors);
            string file = MirFile.Write(program);
            var read = MirFile.Read(file);
            Assert.NotNull(read);
            Assert.Equal(file, MirFile.Write(read));
            Assert.Equal(MirPrinter.Print(program), MirPrinter.Print(read));
        }
        else
        {
            Assert.Contains(errors, e => e.Contains(error, StringComparison.Ordinal));
        }
    }

    private static readonly Place Array = new(new LocalId(1));

    [Fact]
    public void Types_are_checked()
    {
        Expect(null, Return(NewArray, Range(3, Array, start: One), End(3), Range(6, Array, isExclusive: false, One, One), End(6), Drop(1), Zero));
        Expect(null, Return(NewArray, Range(3, Array), Range(6, Behind(3), isExclusive: false, length: One), End(6), End(3), Drop(1), Zero));
        Expect(null, Return(Assign(6, new MirRvalue.ConstSlice(MirType.Int32, [One, One], IsExclusive: false)), End(6), Zero));
        Expect(null, Return(Assign(3, new MirRvalue.ConstSlice(MirType.Int32, [], IsExclusive: true)), End(3), Zero));
        Expect(null, Return(Assign(7, new MirRvalue.Use(new MirOperand.ConstString("a"))), Range(8, new Place(new LocalId(7)), isExclusive: false), End(8), Drop(7), Zero));

        Expect("nothing can have", Return(Assign(3, new MirRvalue.ConstSlice(MirType.Int32, [One], IsExclusive: true)), End(3), Zero)); // It would change data of the program.
        Expect("nothing can have", Return(Assign(6, new MirRvalue.ConstSlice(MirType.Hold, [], IsExclusive: false)), End(6), Zero));
        Expect("not constant", Return(NewArray, Assign(6, new MirRvalue.ConstSlice(MirType.Int32, [new MirOperand.Copy(new Place(new LocalId(2)))], IsExclusive: false)), End(6), Drop(1), Zero));
        Expect("element expected", Return(Assign(6, new MirRvalue.ConstSlice(MirType.Int32, [new MirOperand.ConstBool(true)], IsExclusive: false)), End(6), Zero));
        Expect("assignment expected", Return(NewArray, Range(6, Array, isExclusive: true), End(6), Drop(1), Zero));
        Expect("cannot be borrowed", Return(NewArray, Range(6, Array, isExclusive: false), Range(3, Behind(6)), End(3), End(6), Drop(1), Zero)); // Exclusive from shared.
        Expect("cannot be borrowed", Return(Assign(2, new MirRvalue.Use(One)), Range(3, new Place(new LocalId(2))), End(3), Zero));
        Expect("position or length of a range", Return(NewArray, Range(3, Array, start: new MirOperand.ConstBool(true)), End(3), Drop(1), Zero));
        Expect("may be read before initialization", Return(NewArray, Range(3, Array, start: new MirOperand.Copy(new Place(new LocalId(2)))), End(3), Drop(1), Zero));
        Expect("cannot refer to", Return(NewArray, Range(3, Array), new MirStatement.Rebind(new LocalId(3), Behind(3)), End(3), Drop(1), Zero));
    }

    [Fact]
    public void A_span_can_be_bound_again_after_its_end()
    {
        Expect(null, Return(NewArray, Range(3, Array), End(3), Range(3, Array), End(3), Drop(1), Zero));
        Expect("still live", Return(NewArray, Range(3, Array), Range(3, Array), End(3), Drop(1), Zero));
        Expect("not live", Return(NewArray, Range(3, Array), End(3), Range(4, Behind(3)), End(4), Drop(1), Zero));
    }

    [Fact]
    public void Halves_do_not_conflict_with_each_other_but_with_all_others()
    {
        var write = new MirStatement.Assign(Behind(3).Element(new LocalId(2)), new MirRvalue.Use(new MirOperand.Copy(Behind(4).Element(new LocalId(2)))));
        var index = Assign(2, new MirRvalue.Use(MirOperand.ConstInt32(0)));
        Expect(null, Return(NewArray, index, Split(3, 4, Array), write, End(3), End(4), Drop(1), Zero));
        Expect(null, Return(NewArray, index, Range(5, Array), Split(3, 4, Behind(5)), write, End(4), End(3), End(5), Drop(1), Zero));

        Expect("both halves are", Return(NewArray, Split(3, 3, Array), End(3), Drop(1), Zero));
        Expect("half expected", Return(NewArray, Split(3, 6, Array), End(3), End(6), Drop(1), Zero));
        Expect("position of a split", Return(NewArray, Split(3, 4, Array, new MirOperand.ConstBool(true)), End(3), End(4), Drop(1), Zero));
        Expect("cannot be borrowed", Return(NewArray, Range(6, Array, isExclusive: false), Split(3, 4, Behind(6)), End(3), End(4), End(6), Drop(1), Zero));
        Expect("conflicts with", Return(NewArray, Split(3, 4, Array), Range(5, Array), End(5), End(3), End(4), Drop(1), Zero));
        Expect("conflicts with", Return(NewArray, Split(3, 4, Array), End(3), Range(5, Array), End(5), End(4), Drop(1), Zero));
        Expect("conflicts with", Return(NewArray, Range(5, Array), Split(3, 4, Array), End(3), End(4), End(5), Drop(1), Zero));
        Expect("still live", Return(NewArray, Range(3, Array), Split(3, 4, Behind(3)), End(3), End(4), Drop(1), Zero));
        Expect("during a loan", Return(NewArray, Split(3, 4, Array), End(3), Drop(1), End(4), Zero));
    }

    /// <summary>The block after the branch gets the loans of both ways, whichever it was checked with first.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_join_has_the_loans_of_every_way(bool isOtherFirst)
    {
        var branch = new MirBlock([NewArray, Assign(7, new MirRvalue.Use(new MirOperand.ConstString("a")))], new MirTerminator.CondBranch(new MirOperand.ConstBool(true), new BlockId(1), new BlockId(2)));
        var constant = Assign(6, new MirRvalue.ConstSlice(MirType.Int32, [One], IsExclusive: false));
        MirBlock[] Ways(params MirStatement[] last) =>
        [
            branch,
            Jump(3, isOtherFirst ? constant : Range(6, Array, isExclusive: false)),
            Jump(3, isOtherFirst ? Range(6, Array, isExclusive: false) : constant),
            Return(last),
        ];
        Expect(null, Ways(End(6), Drop(1), Drop(7), Zero));
        Expect("during a loan", Ways(Drop(1), End(6), Drop(7), Zero));
        Expect("conflicts with", Ways(Range(3, Array), End(3), End(6), Drop(1), Drop(7), Zero));
    }

    [Fact]
    public void A_loop_has_the_loans_of_its_last_round()
    {
        MirBlock[] Loop(params MirStatement[] body) =>
        [
            Jump(1, NewArray, Assign(3, new MirRvalue.ConstSlice(MirType.Int32, [], IsExclusive: true))),
            new MirBlock([.. body], new MirTerminator.CondBranch(new MirOperand.ConstBool(true), new BlockId(1), new BlockId(2))),
            Return(End(3), Drop(1), Zero),
        ];
        Expect(null, Loop(End(3), Range(3, Array)));
        Expect("conflicts with", Loop(Range(4, Array), End(3), End(4), Range(3, Array))); // Right only in the first round.
    }

    /// <summary>The length is in the span, so a loan of the elements does not matter. For an array, it is behind the owner.</summary>
    [Fact]
    public void The_length_of_a_lent_span_can_be_read()
    {
        Expect(null, Return(NewArray, Range(3, Array), Range(4, Behind(3)), Assign(0, new MirRvalue.LengthOf(Behind(3))), End(4), End(3), Drop(1)));
        Expect("during an exclusive loan", Return(NewArray, Range(3, Array), Assign(0, new MirRvalue.LengthOf(Array)), End(3), Drop(1)));
        Expect("not live", Return(NewArray, Range(3, Array), End(3), Assign(0, new MirRvalue.LengthOf(Behind(3))), Drop(1)));
    }

    [Fact]
    public void Liveness_ends_both_halves_and_the_span_that_is_bound_again()
    {
        var index = Assign(2, new MirRvalue.Use(MirOperand.ConstInt32(0)));
        var program = Program(Return(
            NewArray,
            index,
            Range(3, Array),
            Split(4, 5, Behind(3)),
            Range(3, Behind(5)),
            Assign(0, new MirRvalue.Use(new MirOperand.Copy(Behind(3).Element(new LocalId(2)))))));
        string text = string.Join('\n', ReferenceLiveness.Run(program).Methods[0].Blocks[0].Statements.Select(s => s switch
        {
            MirStatement.StorageDead dead => $"end {dead.Local.Index}",
            MirStatement.Split => "split",
            MirStatement.Assign { Destination.Root.Index: var root } => $"assign {root}",
            _ => "?",
        }));
        Assert.Equal("assign 1\nassign 2\nassign 3\nsplit\nend 3\nend 4\nassign 3\nend 5\nassign 0\nend 3", text);
        ImmutableArray<CompilerDiagnostic> diagnostics = BorrowAnalysis.Run(ReferenceLiveness.Run(program));
        Assert.Empty(diagnostics);
    }
}
