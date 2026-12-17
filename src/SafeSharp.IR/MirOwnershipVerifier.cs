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

    /// <summary>The borrowed variable of every live reference, except for parameters: their loans belong to the caller.</summary>
    private ImmutableSortedDictionary<int, int> _borrowedBy = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>The number of shared loans of every borrowed variable, or -1 for an exclusive loan.</summary>
    private ImmutableSortedDictionary<int, int> _loans = ImmutableSortedDictionary<int, int>.Empty;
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

    private static bool IsTracked(MirType type) => type.IsOwner || type.IsReference;

    private void Run()
    {
        var atEntry = new (ImmutableSortedSet<int> Live, ImmutableSortedDictionary<int, int> BorrowedBy, ImmutableSortedDictionary<int, int> Loans)?[_method.Blocks.Length];
        atEntry[0] = ([.. Enumerable.Range(1, _method.ParameterCount).Where(i => IsTracked(_method.Locals[i].Type))], _borrowedBy, _loans);
        var pending = new Stack<int>([0]);
        while (pending.TryPop(out int index))
        {
            (_live, _borrowedBy, _loans) = atEntry[index]!.Value;
            _where = $"{_method.Name} {new BlockId(index)}";
            Visit(_method.Blocks[index]);
            foreach (var successor in _method.Blocks[index].Terminator.Successors)
            {
                if (atEntry[successor.Index] is not { } expected)
                {
                    atEntry[successor.Index] = (_live, _borrowedBy, _loans);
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
                case MirStatement.Assign assign:
                    Visit(assign.Value);
                    Write(assign.Destination);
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
            case MirRvalue.AllocateArray allocate:
                Visit(allocate.Length);
                break;
            case MirRvalue.ArrayLength length:
                RequireLive(length.Array, "length of");
                RequireNoExclusiveLoan(length.Array, $"length of {length.Array}");
                break;
            case MirRvalue.Allocate:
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
                RequireAccess(copy.Place, "read");
                RequireNoExclusiveLoan(copy.Place.Root, $"read of {copy.Place}");
                break;
        }
    }

    private void Write(Place place)
    {
        RequireAccess(place, "write");
        RequireNoLoan(place.Root, "write to");
        if (!place.IsOwned && _method.Locals[place.Root.Index].Type.IsOwner)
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
        int root = borrow.Place.Root.Index;
        RequireAccess(borrow.Place, "borrow");
        int loans = _loans.GetValueOrDefault(root);
        if (borrow.IsExclusive ? loans != 0 : loans < 0)
        {
            Error($"loan of {borrow.Place} conflicts with another one");
        }

        _live = _live.Add(reference.Index);
        _borrowedBy = _borrowedBy.SetItem(reference.Index, root);
        _loans = _loans.SetItem(root, borrow.IsExclusive ? -1 : loans + 1);
    }

    private void EndLoan(LocalId reference)
    {
        if (_borrowedBy.TryGetValue(reference.Index, out int root))
        {
            int loans = _loans.GetValueOrDefault(root); // Absent only if an error was already reported.
            _borrowedBy = _borrowedBy.Remove(reference.Index);
            _loans = loans > 1 ? _loans.SetItem(root, loans - 1) : _loans.Remove(root);
        }
    }

    private void Consume(LocalId local, string what)
    {
        RequireLive(local, what);
        RequireNoLoan(local, what);
        _live = _live.Remove(local.Index);
    }

    /// <summary>A field or element needs a live owner, and a referent needs a bound reference.</summary>
    private void RequireAccess(Place place, string what)
    {
        if (place.Index is { } index)
        {
            Visit(new MirOperand.Copy(new Place(index)));
        }

        if (place.IsOwned || place.IsReferent)
        {
            RequireLive(place.Root, $"{what} through");
        }
    }

    private void RequireNoExclusiveLoan(LocalId root, string what)
    {
        if (_loans.GetValueOrDefault(root.Index) < 0)
        {
            Error($"{what} during an exclusive loan");
        }
    }

    private void RequireLive(LocalId local, string what)
    {
        if (!_live.Contains(local.Index))
        {
            Error($"{what} {local}, which is not live");
        }
    }

    private void RequireNoLoan(LocalId root, string what)
    {
        if (_loans.ContainsKey(root.Index))
        {
            Error($"{what} {root} during a loan");
        }
    }

    private void Error(string message) => _errors.Add($"{_where}: {message}");

    private static string Format(IEnumerable<int> locals) => string.Join(", ", locals.Select(i => new LocalId(i)));
}
