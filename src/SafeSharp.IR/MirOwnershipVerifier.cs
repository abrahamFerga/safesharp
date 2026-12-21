using System.Collections.Immutable;

namespace SafeSharp.IR;

/// <summary>
/// Checks that every owned object is freed or transferred exactly once, that references are used only while they are
/// bound, and that no access violates a loan. After ownership elaboration the live owners, live references and loans at
/// each block are exact, so one visit per block is enough: every further incoming edge must agree with the first. This
/// shares no code with the analyses that checked the source program.
/// </summary>
internal sealed class MirOwnershipVerifier
{
    private readonly MirMethod _method;
    private readonly List<string> _errors;

    /// <summary>Owners that own an object and references that are bound.</summary>
    private ImmutableSortedSet<int> _live = [];

    /// <summary>The loan of every live reference, except for parameters: their loans belong to the caller.</summary>
    private ImmutableDictionary<int, MirRvalue.Borrow> _loans = ImmutableDictionary<int, MirRvalue.Borrow>.Empty;

    /// <summary>The owners that must stay in their place, by the local that holds them.</summary>
    private ImmutableDictionary<int, MirRvalue.Hold> _holds = ImmutableDictionary<int, MirRvalue.Hold>.Empty;
    private string _where = "";

    private MirOwnershipVerifier(MirMethod method, List<string> errors)
    {
        _method = method;
        _errors = errors;
    }

    /// <summary>Requires a method whose structure and types have already been verified.</summary>
    public static void Verify(MirMethod method, List<string> errors)
    {
        if (method.Locals.Any(l => IsTracked(l.Type)))
        {
            new MirOwnershipVerifier(method, errors).Run();
        }
    }

    private static bool IsTracked(MirType type) => type.IsOwner || type.IsLoan;

    private void Run()
    {
        var atEntry = new (ImmutableSortedSet<int> Live, ImmutableDictionary<int, MirRvalue.Borrow> Loans, ImmutableDictionary<int, MirRvalue.Hold> Holds)?[_method.Blocks.Length];
        atEntry[0] = ([.. Enumerable.Range(1, _method.ParameterCount).Where(i => IsTracked(_method.Locals[i].Type))], _loans, _holds);
        var pending = new Stack<int>([0]);
        while (pending.TryPop(out int index))
        {
            (_live, _loans, _holds) = atEntry[index]!.Value;
            _where = $"{_method.Name} {new BlockId(index)}";
            Visit(_method.Blocks[index]);
            foreach (var successor in _method.Blocks[index].Terminator.Successors)
            {
                if (atEntry[successor.Index] is not { } expected)
                {
                    atEntry[successor.Index] = (_live, _loans, _holds);
                    pending.Push(successor.Index);
                }
                else if (!ReferenceEquals(expected.Live, _live) && !expected.Live.SetEquals(_live))
                {
                    // The loans need no comparison: the caller or a single statement binds each reference, so they follow
                    // from the live ones.
                    Error($"live owners and references [{Format(_live)}] do not match [{Format(expected.Live)}] expected by {successor}");
                }
            }
        }
    }

    private void Visit(MirBlock block)
    {
        foreach (var statement in block.Statements)
        {
            switch (statement)
            {
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    Borrow(borrow, assign.Destination.Root);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Hold hold } assign:
                    Hold(hold, assign.Destination.Root);
                    break;
                case MirStatement.Assign assign:
                    Visit(assign.Value);
                    Write(assign.Destination);
                    break;
                case MirStatement.Replace replace:
                    Visit(replace.Value);
                    Write(replace.Destination);
                    break;
                case MirStatement.Check check:
                    Read(check.Place, "check of");
                    break;
                case MirStatement.Rebind rebind:
                    RequireBorrow(rebind.Place, _method.Locals[rebind.Reference.Index].Type.Kind == MirTypeKind.ExclusiveReference);
                    break;
                case MirStatement.Write write:
                    Visit(write.Value);
                    break;
                case MirStatement.WriteLineEnd:
                    break;
                case MirStatement.Drop drop:
                    Consume(drop.Owner, "drop of");
                    break;
                case MirStatement.StorageDead dead:
                    Consume(dead.Local, "end of");
                    EndLoan(dead.Local);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
            }
        }

        switch (block.Terminator)
        {
            case MirTerminator.Goto:
                break;

            case MirTerminator.CondBranch branch:
                Visit(branch.Condition);
                break;

            case MirTerminator.Call call:
                foreach (var argument in call.Arguments)
                {
                    Visit(argument);
                }

                // Ended only now, because the loans of all arguments last until the call returns.
                foreach (var argument in call.Arguments.OfType<MirOperand.Move>())
                {
                    EndLoan(argument.Source);
                }

                if (call.Destination is { } destination)
                {
                    Write(destination);
                }

                break;

            case MirTerminator.Return:
                if (_method.ReturnType.IsOwner)
                {
                    Consume(LocalId.Return, "return of");
                }

                if (!_live.IsEmpty)
                {
                    Error($"returns without ending [{Format(_live)}]");
                }

                break;

            default:
                throw new InvalidOperationException($"Unknown terminator {block.Terminator.GetType().Name}.");
        }
    }

    private void Visit(MirRvalue value)
    {
        switch (value)
        {
            case MirRvalue.Use use:
                Visit(use.Operand);
                break;
            case MirRvalue.Unary unary:
                Visit(unary.Operand);
                break;
            case MirRvalue.Binary binary:
                Visit(binary.Left);
                Visit(binary.Right);
                break;
            case MirRvalue.Convert convert:
                Visit(convert.Operand);
                break;
            case MirRvalue.Construct construct:
                foreach (var field in construct.Fields)
                {
                    Visit(field);
                }

                break;
            case MirRvalue.AllocateArray allocate:
                Visit(allocate.Length);
                break;
            case MirRvalue.LengthOf length:
                Read(length.Place, "length of");
                break;
            case MirRvalue.Take take:
                RequireAccess(take.Place, "move from", isContent: true);
                RequireNoLoan(take.Place, "move from");
                break;
            case MirRvalue.IsNull test:
                Read(test.Place, "read of");
                break;
            case MirRvalue.Wrap wrap:
                Consume(wrap.Source, "move from");
                break;
            case MirRvalue.Unwrap unwrap:
                Consume(unwrap.Source, "move from");
                break;
            case MirRvalue.ReadInput:
                break;
            default:
                throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
        }
    }

    private void Visit(MirOperand operand)
    {
        switch (operand)
        {
            case MirOperand.Move move:
                Consume(move.Source, "move from");
                break;
            case MirOperand.Copy copy:
                Read(copy.Place, "read of");
                break;
        }
    }

    private void Read(Place place, string what)
    {
        RequireAccess(place, what, isContent: true);
        foreach (var loan in LoansOf(place).Where(l => l.IsExclusive))
        {
            Error($"{what} {place} during an exclusive loan of {loan.Place}");
        }
    }

    private void Write(Place place)
    {
        RequireAccess(place, "write to", isContent: !place.IsLocal);
        RequireNoLoan(place, "write to");
        if (place.IsLocal && _method.Locals[place.Root.Index].Type.IsOwner)
        {
            if (_live.Contains(place.Root.Index))
            {
                Error($"assignment to live owner {place.Root}");
            }

            _live = _live.Add(place.Root.Index);
        }
    }

    private void Borrow(MirRvalue.Borrow borrow, LocalId reference)
    {
        RequireBorrow(borrow.Place, borrow.IsExclusive);
        _live = _live.Add(reference.Index);
        _loans = _loans.SetItem(reference.Index, borrow);
    }

    private void Hold(MirRvalue.Hold hold, LocalId local)
    {
        RequireAccess(hold.Place, "hold of", isContent: true);
        foreach (var loan in _loans.Values.Where(l => l.IsExclusive && hold.Forbids(l.Place)))
        {
            Error($"hold of {hold.Place} conflicts with the loan of {loan.Place}");
        }

        _live = _live.Add(local.Index);
        _holds = _holds.SetItem(local.Index, hold);
    }

    private void RequireBorrow(Place place, bool isExclusive)
    {
        RequireAccess(place, "borrow of", isContent: true);
        if (isExclusive)
        {
            RequireNoHold(place, "exclusive borrow of");
        }

        foreach (var loan in LoansOf(place).Where(l => l.IsExclusive || isExclusive))
        {
            Error($"loan of {place} conflicts with the one of {loan.Place}");
        }
    }

    private void EndLoan(LocalId reference)
    {
        _loans = _loans.Remove(reference.Index);
        _holds = _holds.Remove(reference.Index);
    }

    private void Consume(LocalId local, string what)
    {
        RequireLive(local, what);
        RequireNoLoan(new Place(local), what);
        _live = _live.Remove(local.Index);
    }

    /// <param name="isContent">Whether the place must already hold something: only assigning a whole variable needs nothing.</param>
    private void RequireAccess(Place place, string what, bool isContent)
    {
        foreach (var index in place.Indexes)
        {
            Read(new Place(index), "index by");
        }

        if (isContent && IsTracked(_method.Locals[place.Root.Index].Type))
        {
            RequireLive(place.Root, what);
        }
    }

    private void RequireLive(LocalId local, string what)
    {
        if (!_live.Contains(local.Index))
        {
            Error($"{what} {local}, which is not live");
        }
    }

    private void RequireNoHold(Place place, string what)
    {
        foreach (var hold in _holds.Values.Where(h => h.Forbids(place)))
        {
            Error($"{what} {place} during a hold of {hold.Place}");
        }
    }

    private void RequireNoLoan(Place place, string what)
    {
        RequireNoHold(place, what);
        foreach (var loan in LoansOf(place))
        {
            Error($"{what} {place} during a loan of {loan.Place}");
        }
    }

    private IEnumerable<MirRvalue.Borrow> LoansOf(Place place) => _loans.IsEmpty ? [] : _loans.Values.Where(l => MayOverlap(l.Place, place));

    /// <summary>Two places are separate only if they go through different fields of the same object.</summary>
    private static bool MayOverlap(Place a, Place b)
    {
        if (a.Root != b.Root)
        {
            return false;
        }

        for (int i = 0; i < Math.Min(a.Path.Length, b.Path.Length); i++)
        {
            if (a.Path[i] is MirProjection.Field first && b.Path[i] is MirProjection.Field second && first.Id != second.Id)
            {
                return false;
            }
        }

        return true;
    }

    private void Error(string message) => _errors.Add($"{_where}: {message}");

    private static string Format(IEnumerable<int> locals) => string.Join(", ", locals.Select(i => new LocalId(i)));
}
