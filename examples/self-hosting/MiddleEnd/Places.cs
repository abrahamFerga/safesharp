using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

// What a place in a method is and who uses it: MirFacts.cs of the compiler.
internal static class Places
{
    // The places that a statement uses, in the order of the compiler. What it assigns comes last.
    public static void Of(in Mir mir, Statement statement, ref List<Place> places)
    {
        places.Clear();
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                AddOf(in mir, statement.Value, ref places);
                places.Add(statement.Place);
                break;
            case StatementKind.Replace:
                AddOf(in mir, statement.Value.FirstOperand, 1, ref places);
                places.Add(statement.Place);
                break;
            case StatementKind.Split:
                AddOf(in mir, statement.Value.FirstOperand, 1, ref places);
                places.Add(statement.Place);
                break;
            case StatementKind.Check:
            case StatementKind.Rebind:
                places.Add(statement.Place);
                break;
            case StatementKind.Write:
                AddOf(in mir, statement.Value.FirstOperand, statement.Value.OperandCount, ref places);
                break;
        }
    }

    public static void OfValue(in Mir mir, Rvalue value, ref List<Place> places)
    {
        places.Clear();
        AddOf(in mir, value, ref places);
    }

    // The places that the terminator of a block uses, and last the one of the result of a call.
    public static void OfTerminator(in Mir mir, Block block, ref List<Place> places)
    {
        places.Clear();
        AddOf(in mir, block.FirstOperand, block.OperandCount, ref places);
        if (block.Kind == TerminatorKind.Call && block.HasDestination)
        {
            places.Add(block.Destination);
        }
    }

    private static void AddOf(in Mir mir, Rvalue value, ref List<Place> places)
    {
        for (int i = 0; i < value.PieceCount; i++)
        {
            var piece = mir.Pieces[value.FirstPiece + i];
            if (piece.Kind != PieceKind.Value)
            {
                places.Add(piece.Characters);
            }

            AddOf(in mir, piece.FirstOperand, piece.OperandCount, ref places);
        }

        AddOf(in mir, value.FirstOperand, value.OperandCount, ref places);
        if (HasPlace(value.Kind))
        {
            places.Add(value.Place);
        }
    }

    // Whether the value has a place, and not only a local in its field for one.
    public static bool HasPlace(RvalueKind kind) => kind is RvalueKind.Share or RvalueKind.LengthOf or RvalueKind.Borrow or RvalueKind.Hold
        or RvalueKind.Take or RvalueKind.IsNull or RvalueKind.IsClass or RvalueKind.OpenFile or RvalueKind.Transfer or RvalueKind.BorrowRange;

    private static void AddOf(in Mir mir, int firstOperand, int count, ref List<Place> places)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = mir.Operands[firstOperand + i];
            if (operand.Kind == OperandKind.Copy)
            {
                places.Add(operand.Place);
            }
        }
    }

    // Whether the block ends with a branch on whether a place is null. The branch is taken if it is.
    public static bool ComparesWithNull(in Mir mir, Block block, out Place tested) => Tests(in mir, block, RvalueKind.IsNull, out tested);

    // Whether a place certainly has an object after the branch at the end of a block: for the second successor of a comparison with
    // null, and for the first one of a test of its class.
    public static bool HasObject(in Mir mir, Block block, int successor, out Place tested) =>
        Tests(in mir, block, successor == 1 ? RvalueKind.IsNull : RvalueKind.IsClass, out tested);

    private static bool Tests(in Mir mir, Block block, RvalueKind kind, out Place tested)
    {
        tested = new Place();
        if (block.Kind != TerminatorKind.CondBranch || block.StatementCount == 0)
        {
            return false;
        }

        var condition = mir.Operands[block.FirstOperand];
        var last = mir.Statements[block.FirstStatement + block.StatementCount - 1];
        if (condition.Kind != OperandKind.Copy
            || last.Kind != StatementKind.Assign
            || last.Value.Kind != kind
            || !mir.IsSamePlace(last.Place, condition.Place))
        {
            return false;
        }

        tested = last.Value.Place;
        return true;
    }

    // The source of a value that an assignment only moves to a local, or -1.
    public static int MovedLocal(in Mir mir, Statement assign)
    {
        if (assign.Place.Count > 0)
        {
            return -1;
        }

        if (assign.Value.Kind is RvalueKind.Wrap or RvalueKind.Unwrap or RvalueKind.Upcast or RvalueKind.Downcast)
        {
            return assign.Value.Place.Root;
        }

        if (assign.Value.Kind != RvalueKind.Use)
        {
            return -1;
        }

        var operand = mir.Operands[assign.Value.FirstOperand];
        return operand.Kind == OperandKind.Move ? operand.Place.Root : -1;
    }

    // How C# writes the place, or null if its local has no name.
    public static string? Describe(in Mir mir, MethodInfo method, Place place)
    {
        var local = mir.Locals[method.FirstLocal + place.Root];
        if (local.Name < 0)
        {
            return null;
        }

        var text = new StringBuilder(mir.Strings[local.Name]);
        int type = local.Type;
        for (int i = 0; i < place.Count; i++)
        {
            var projection = mir.Projections[place.First + i];
            if (projection.Kind == ProjectionKind.Field)
            {
                var field = mir.Fields[mir.Classes[mir.Types[type].Class].FirstField + projection.Id];
                text.Append('.').Append(mir.Strings[field.Name]);
            }
            else
            {
                text.Append(projection.Kind == ProjectionKind.Index ? "[...]" : "");
            }

            type = Step(in mir, type, projection);
        }

        return text.ToString();
    }

    public static int TypeOf(in Mir mir, MethodInfo method, Place place)
    {
        int type = mir.Locals[method.FirstLocal + place.Root].Type;
        for (int i = 0; i < place.Count; i++)
        {
            type = Step(in mir, type, mir.Projections[place.First + i]);
        }

        return type;
    }

    // The type of a part of a value.
    private static int Step(in Mir mir, int type, Projection projection)
    {
        if (projection.Kind == ProjectionKind.Field)
        {
            return mir.Fields[mir.Classes[mir.Types[type].Class].FirstField + projection.Id].Type;
        }

        if (projection.Kind == ProjectionKind.As)
        {
            return mir.BehindInterface(projection.Id);
        }

        int element = mir.ElementOf(type);
        return element < 0 ? (int)TypeKind.Char : element; // Of a string, only a character.
    }

    // Where the local is used next after a statement of a block, on any path, or -1.
    public static int FindNextUse(in Mir mir, MethodInfo method, int local, int block, int statement)
    {
        var isVisited = new bool[method.BlockCount];
        var places = new List<Place>();
        var pending = new Queue<int>();
        pending.Enqueue(block);
        int first = statement;
        while (pending.TryDequeue(out int index))
        {
            var current = mir.Blocks[method.FirstBlock + index];
            for (int i = first; i < current.StatementCount; i++)
            {
                var candidate = mir.Statements[current.FirstStatement + i];
                Of(in mir, candidate, ref places);
                if (candidate.Span >= 0 && HasRoot(in places, local))
                {
                    return candidate.Span;
                }
            }

            first = 0;
            OfTerminator(in mir, current, ref places);
            if (current.Kind == TerminatorKind.Call && current.Span >= 0 && (HasRoot(in places, local) || Moves(in mir, current, local)))
            {
                return current.Span;
            }

            for (int i = 0; i < Mir.SuccessorCount(current); i++)
            {
                int next = Mir.Successor(current, i);
                if (!isVisited[next])
                {
                    isVisited[next] = true;
                    pending.Enqueue(next);
                }
            }
        }

        return -1;
    }

    private static bool HasRoot(in List<Place> places, int local)
    {
        foreach (var place in places)
        {
            if (place.Root == local)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Moves(in Mir mir, Block call, int local)
    {
        for (int i = 0; i < call.OperandCount; i++)
        {
            var argument = mir.Operands[call.FirstOperand + i];
            if (argument.Kind == OperandKind.Move && argument.Place.Root == local)
            {
                return true;
            }
        }

        return false;
    }
}
