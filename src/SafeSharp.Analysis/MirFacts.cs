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

    /// <summary>The places of the owners before and after an assignment that only moves one between locals.</summary>
    public static (Place From, Place To)? Transfer(MirStatement.Assign assign) => assign switch
    {
        { Destination.IsLocal: false } => null,
        { Value: MirRvalue.Use { Operand: MirOperand.Move move } } => (new Place(move.Source), assign.Destination),
        { Value: MirRvalue.Wrap wrap } => (new Place(wrap.Source), assign.Destination.NonNull()),
        { Value: MirRvalue.Unwrap unwrap } => (new Place(unwrap.Source).NonNull(), assign.Destination),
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
            if (projection is MirProjection.Field { Id: var id })
            {
                var field = program.Classes[type.Class.Index].Fields[id.Index];
                text = $"{text}.{field.Name}";
                type = field.Type;
            }
            else
            {
                text += projection is MirProjection.Index ? "[...]" : "";
                type = type.Element ?? MirType.Char;
            }
        }

        return text;
    }
}
