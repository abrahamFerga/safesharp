using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>Questions about MIR that more than one analysis asks.</summary>
internal static class MirFacts
{
    /// <summary>
    /// The place that the branch at the end of a block compares with null, if it does. It goes to its first successor if
    /// the place is null.
    /// </summary>
    public static Place? ComparedWithNull(MirBlock block) =>
        block.Terminator is MirTerminator.CondBranch { Condition: MirOperand.Copy condition }
            && block.Statements is [.., MirStatement.Assign { Value: MirRvalue.IsNull test } assign]
            && assign.Destination == condition.Place
                ? test.Place
                : null;

    /// <summary>
    /// The place that certainly has an object after the branch at the end of a block, if any. It is not null for the second successor of
    /// a comparison with null, and for the first one of a test of its class.
    /// </summary>
    public static Place? HasObject(MirBlock block, int successor) =>
        successor == 1 ? ComparedWithNull(block)
        : block.Terminator is MirTerminator.CondBranch { Condition: MirOperand.Copy condition }
            && block.Statements is [.., MirStatement.Assign { Value: MirRvalue.IsClass test } assign]
            && assign.Destination == condition.Place
                ? test.Place
                : null;

    /// <summary>The places of the owners before and after an assignment that only moves one between locals.</summary>
    public static (Place From, Place To)? Transfer(MirStatement.Assign assign) => assign switch
    {
        { Destination.IsLocal: false } => null,
        { Value: MirRvalue.Use { Operand: MirOperand.Move move } } => (new Place(move.Source), assign.Destination),
        { Value: MirRvalue.Wrap wrap } => (new Place(wrap.Source), assign.Destination.NonNull()),
        { Value: MirRvalue.Unwrap unwrap } => (new Place(unwrap.Source).NonNull(), assign.Destination),
        { Value: MirRvalue.Downcast downcast } => (new Place(downcast.Source).As(downcast.Class), assign.Destination),
        _ => null,
    };

    /// <summary>The places that a statement uses, in the order in which it uses them.</summary>
    public static IEnumerable<Place> PlacesOf(MirStatement statement) => statement switch
    {
        MirStatement.Assign assign => PlacesOf(assign.Value).Append(assign.Destination),
        MirStatement.Replace replace => PlacesOf([replace.Value]).Append(replace.Destination),
        MirStatement.Check check => [check.Place],
        MirStatement.Rebind rebind => [rebind.Place],
        MirStatement.Split split => PlacesOf([split.Position]).Append(split.Source),
        MirStatement.Write write => PlacesOf(write.Values),
        MirStatement.StorageDead or MirStatement.Drop or MirStatement.Close or MirStatement.WriteLineEnd => [],
        _ => throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}."),
    };

    public static IEnumerable<Place> PlacesOf(MirRvalue value) => value switch
    {
        MirRvalue.Use use => PlacesOf([use.Operand]),
        MirRvalue.Unary unary => PlacesOf([unary.Operand]),
        MirRvalue.Binary binary => PlacesOf([binary.Left, binary.Right]),
        MirRvalue.Convert convert => PlacesOf([convert.Operand]),
        MirRvalue.Construct construct => PlacesOf(construct.Fields),
        MirRvalue.AllocateArray allocate => PlacesOf([allocate.Length]),
        MirRvalue.NewArray array => PlacesOf(array.Elements),
        MirRvalue.Share share => [share.Place],
        MirRvalue.Join join => join.Pieces.SelectMany(p => (p.Characters is { } place ? [place] : Enumerable.Empty<Place>()).Concat(PlacesOf(p.Operands))),
        MirRvalue.Repeat repeat => PlacesOf([repeat.Character, repeat.Count]),
        MirRvalue.LengthOf length => [length.Place],
        MirRvalue.Borrow borrow => [borrow.Place],
        MirRvalue.BorrowRange range => PlacesOf(range.Bounds).Append(range.Source),
        MirRvalue.Hold hold => [hold.Place],
        MirRvalue.Take take => [take.Place],
        MirRvalue.IsNull test => [test.Place],
        MirRvalue.IsClass test => [test.Place],
        MirRvalue.OpenFile open => [open.Path],
        MirRvalue.SystemCall call => PlacesOf(call.Arguments),
        MirRvalue.Transfer transfer => PlacesOf([transfer.Handle, transfer.Start, transfer.Count]).Append(transfer.Buffer),
        MirRvalue.Wrap or MirRvalue.Unwrap or MirRvalue.Upcast or MirRvalue.Downcast or MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.LendNull or MirRvalue.ConstSlice => [],
        _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
    };

    private static IEnumerable<Place> PlacesOf(IEnumerable<MirOperand> operands) => operands.OfType<MirOperand.Copy>().Select(c => c.Place);

    public static IEnumerable<Place> PlacesOf(MirTerminator terminator) => terminator switch
    {
        MirTerminator.CondBranch branch => PlacesOf([branch.Condition]),
        MirTerminator.Call { Destination: { } destination } call => PlacesOf(call.Arguments).Append(destination),
        MirTerminator.Call call => PlacesOf(call.Arguments),
        _ => [],
    };

    /// <summary>The source of the nearest statement at or after a position that can use a local, if it is known.</summary>
    public static SourceSpan? FindNextUse(MirMethod method, LocalId local, int block, int statement)
    {
        var visited = new HashSet<int>();
        var pending = new Queue<(int Block, int Statement)>([(block, statement)]);
        while (pending.TryDequeue(out var start))
        {
            var (statements, terminator) = method.Blocks[start.Block];
            for (int i = start.Statement; i < statements.Length; i++)
            {
                if (PlacesOf(statements[i]).Any(p => p.Root == local) && SpanOf(statements[i]) is { } found)
                {
                    return found;
                }
            }

            if (terminator is MirTerminator.Call { Span: { } called } call
                && (PlacesOf(call).Any(p => p.Root == local) || call.Arguments.Contains(new MirOperand.Move(local))))
            {
                return called;
            }

            foreach (var successor in terminator.Successors.Where(b => visited.Add(b.Index)))
            {
                pending.Enqueue((successor.Index, 0));
            }
        }

        return null;
    }

    private static SourceSpan? SpanOf(MirStatement statement) => statement switch
    {
        MirStatement.Assign assign => assign.Span,
        MirStatement.Replace replace => replace.Span,
        MirStatement.Check check => check.Span,
        MirStatement.Rebind rebind => rebind.Span,
        MirStatement.Split split => split.Span,
        _ => null,
    };

    /// <summary>The place as C# writes it, or null if it starts at a temporary.</summary>
    public static string? Describe(MirProgram program, MirMethod method, Place place)
    {
        var type = method.Locals[place.Root.Index].Type;
        if (method.Locals[place.Root.Index].Name is not { } text)
        {
            return null;
        }

        foreach (var projection in place.Path)
        {
            text += projection switch
            {
                MirProjection.Field { Id: var id } => $".{program.Classes[type.Class.Index].Fields[id.Index].Name}",
                MirProjection.Index => "[...]",
                _ => "",
            };
            type = Step(program, type, projection);
        }

        return text;
    }

    public static MirType TypeOf(MirProgram program, MirMethod method, Place place) =>
        place.Path.Aggregate(method.Locals[place.Root.Index].Type, (type, projection) => Step(program, type, projection));

    /// <summary>The type of a part of a value.</summary>
    private static MirType Step(MirProgram program, MirType type, MirProjection projection) => projection switch
    {
        MirProjection.Field { Id: var id } => program.Classes[type.Class.Index].Fields[id.Index].Type,
        MirProjection.As { Class: var known } => MirType.Owner(known),
        _ => type.Element ?? MirType.Char, // Of a string, only a character.
    };
}
