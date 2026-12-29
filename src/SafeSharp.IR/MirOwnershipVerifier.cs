using System.Collections.Immutable;

namespace SafeSharp.IR;

/// <summary>
/// Checks that every owned object, every share of a string and every struct with one of them is released or transferred exactly once, that references are used only while they are
/// bound, that no access violates a loan, and that a returned reference refers to a place behind a reference parameter
/// that is not scoped. After ownership elaboration the live owners and live references at each block are exact, so every
/// further incoming edge must agree with the first. A span can come from another place on each edge (ADR-0050). It then holds the
/// loans of all of them, and the block is visited again until no edge brings a new loan. This
/// shares no code with the analyses that checked the source program.
/// </summary>
internal sealed class MirOwnershipVerifier
{
    private readonly MirProgram _program;
    private readonly MirMethod _method;
    private readonly List<string> _errors;

    /// <summary>What was reported about this method, because a block can be visited more than once.</summary>
    private readonly HashSet<string> _reported = [];

    /// <summary>
    /// Owners that own an object, strings that have a share, structs with one of these, and references that are bound. A struct stays
    /// live when something is taken out of it, because it always has a value that can be dropped.
    /// </summary>
    private ImmutableSortedSet<int> _live = [];

    /// <summary>
    /// The loans that every live reference holds: the one of its own place, and those of the reference on the way there.
    /// Parameters are missing, because their loans belong to the caller.
    /// </summary>
    private ImmutableDictionary<int, ImmutableArray<Loan>> _loans = ImmutableDictionary<int, ImmutableArray<Loan>>.Empty;

    /// <summary>The owners that must stay in their place, by the local that holds them.</summary>
    private ImmutableDictionary<int, MirRvalue.Hold> _holds = ImmutableDictionary<int, MirRvalue.Hold>.Empty;
    private readonly SharedValues _shares;
    private string _where = "";

    private MirOwnershipVerifier(MirProgram program, SharedValues shares, MirMethod method, List<string> errors)
    {
        _shares = shares;
        _program = program;
        _method = method;
        _errors = errors;
    }

    /// <summary>Requires a method whose structure and types have already been verified.</summary>
    public static void Verify(MirProgram program, SharedValues shares, MirMethod method, List<string> errors)
    {
        if (method.Locals.Any(l => shares.IsReleased(l.Type) || l.Type.IsLoan))
        {
            new MirOwnershipVerifier(program, shares, method, errors).Run();
        }
    }

    private readonly record struct Loan(Place Place, bool IsExclusive);

    private bool IsTracked(MirType type) => _shares.IsReleased(type) || type.IsLoan;

    private void Run()
    {
        var atEntry = new (ImmutableSortedSet<int> Live, ImmutableDictionary<int, ImmutableArray<Loan>> Loans, ImmutableDictionary<int, MirRvalue.Hold> Holds)?[_method.Blocks.Length];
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
                    Error($"live owners and references [{Format(_live)}] do not match [{Format(expected.Live)}] expected by {successor}");
                }
                else if (!ReferenceEquals(expected.Loans, _loans) && Join(expected.Loans, _loans) is var all && !ReferenceEquals(expected.Loans, all))
                {
                    atEntry[successor.Index] = expected with { Loans = all };
                    pending.Push(successor.Index);
                }
            }
        }
    }

    /// <summary>
    /// The loans that are active on one of two edges, or the first ones themselves if the second ones have no other. Holds need no
    /// comparison, because one statement binds each of them.
    /// </summary>
    private static ImmutableDictionary<int, ImmutableArray<Loan>> Join(
        ImmutableDictionary<int, ImmutableArray<Loan>> expected, ImmutableDictionary<int, ImmutableArray<Loan>> incoming)
    {
        foreach (var (holder, loans) in incoming)
        {
            var known = expected.GetValueOrDefault(holder, []);
            Loan[] added = [.. loans.Except(known)];
            if (added.Length > 0 || !expected.ContainsKey(holder))
            {
                expected = expected.SetItem(holder, known.AddRange(added));
            }
        }

        return expected;
    }

    private void Visit(MirBlock block)
    {
        foreach (var statement in block.Statements)
        {
            switch (statement)
            {
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    Borrow(borrow.Place, borrow.IsExclusive, assign.Destination.Root);
                    break;
                case MirStatement.Assign { Value: MirRvalue.BorrowRange range } assign:
                    foreach (var bound in range.Bounds)
                    {
                        Visit(bound);
                    }

                    Borrow(range.Source, range.IsExclusive, assign.Destination.Root);
                    break;
                case MirStatement.Split split:
                    Visit(split.Position);
                    Borrow(split.Source, isExclusive: true, split.First);

                    // The second half has no element of the first one, so only this loan does not matter to it.
                    var first = _loans[split.First.Index];
                    _loans = _loans.Remove(split.First.Index);
                    Borrow(split.Source, isExclusive: true, split.Second);
                    _loans = _loans.SetItem(split.First.Index, first);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Hold hold } assign:
                    Hold(hold, assign.Destination.Root);
                    break;
                case MirStatement.Assign { Value: MirRvalue.LendNull or MirRvalue.ConstSlice, Destination.Root: var lent }:
                    // The place that always holds null belongs to nobody, and nobody can change constant elements.
                    RequireNotLive(lent);
                    _live = _live.Add(lent.Index);
                    _loans = _loans.SetItem(lent.Index, []);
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
                    foreach (var part in write.Values)
                    {
                        Visit(part);
                    }

                    break;
                case MirStatement.WriteLineEnd:
                    break;
                case MirStatement.Drop drop:
                    Consume(drop.Owner, "drop of");
                    break;
                case MirStatement.Close close:
                    Consume(close.Owner, "close of");
                    break;
                case MirStatement.StorageDead dead:
                    // Something can still be borrowed through a reference that ends, because it holds the same loans.
                    RequireLive(dead.Local, "end of");
                    RequireNoHold(new Place(dead.Local), "end of");
                    _live = _live.Remove(dead.Local.Index);
                    EndLoans(dead.Local);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
            }
        }

        switch (block.Terminator)
        {
            case MirTerminator.Goto or MirTerminator.Fail:
                break;

            case MirTerminator.CondBranch branch:
                Visit(branch.Condition);
                break;

            case MirTerminator.Call call:
                foreach (var argument in call.Arguments)
                {
                    Visit(argument);
                }

                // A returned reference refers to something that one of the references that are not scoped lends.
                var callee = _program.Methods[call.Callee.Index];
                var returned = callee.ReturnType.IsReference ? Transferred(call, callee) : [];

                // Ended only now, because the loans of all arguments last until the call returns.
                foreach (var argument in call.Arguments.OfType<MirOperand.Move>())
                {
                    EndLoans(argument.Source);
                }

                if (call.Destination is { } destination && callee.ReturnType.IsReference)
                {
                    RequireNotLive(destination.Root);
                    _live = _live.Add(destination.Root.Index);
                    _loans = _loans.SetItem(destination.Root.Index, returned);
                }
                else if (call.Destination is { } result)
                {
                    Write(result);
                }

                break;

            case MirTerminator.Return:
                if (_shares.IsReleased(_method.ReturnType))
                {
                    Consume(LocalId.Return, "return of");
                }
                else if (_method.ReturnType.IsReference)
                {
                    Consume(LocalId.Return, "return of");
                    EndLoans(LocalId.Return);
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
            case MirRvalue.NewArray array:
                foreach (var element in array.Elements)
                {
                    Visit(element);
                }

                break;
            case MirRvalue.AllocateArray allocate:
                Visit(allocate.Length);
                break;
            case MirRvalue.Share share:
                Read(share.Place, "share of");
                break;
            case MirRvalue.Join join:
                foreach (var piece in join.Pieces)
                {
                    if (piece.Characters is { } place)
                    {
                        Read(place, "read of");
                    }

                    foreach (var operand in piece.Operands)
                    {
                        Visit(operand);
                    }
                }

                break;
            case MirRvalue.Repeat repeat:
                Visit(repeat.Character);
                Visit(repeat.Count);
                break;
            case MirRvalue.LengthOf { Place: { Path: [MirProjection.Referent], Root: var span } } when _method.Locals[span.Index].Type.IsSpan:
                RequireLive(span, "length of"); // It is in the span, not in what the span lends.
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
            case MirRvalue.IsClass test:
                Read(test.Place, "read of");
                break;
            case MirRvalue.Upcast upcast:
                Consume(upcast.Source, "move from");
                break;
            case MirRvalue.Downcast downcast:
                Consume(downcast.Source, "move from");
                break;
            case MirRvalue.Wrap wrap:
                Consume(wrap.Source, "move from");
                break;
            case MirRvalue.Unwrap unwrap:
                Consume(unwrap.Source, "move from");
                break;
            case MirRvalue.SystemCall call:
                foreach (var argument in call.Arguments)
                {
                    Visit(argument);
                }

                break;
            case MirRvalue.OpenFile open:
                Read(open.Path, "read of");
                break;
            case MirRvalue.Transfer transfer:
                Visit(transfer.Handle);
                Visit(transfer.Start);
                Visit(transfer.Count);
                if (transfer.IsWrite)
                {
                    Read(transfer.Buffer, "read of");
                }
                else
                {
                    RequireAccess(transfer.Buffer, "write to", isContent: true);
                    RequireNoLoan(transfer.Buffer, "write to");
                }

                break;
            case MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.LendNull:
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
        if (place.IsLocal && _shares.IsReleased(_method.Locals[place.Root.Index].Type))
        {
            if (_live.Contains(place.Root.Index))
            {
                Error($"assignment to live owner {place.Root}");
            }

            _live = _live.Add(place.Root.Index);
        }
    }

    private void Borrow(Place place, bool isExclusive, LocalId reference)
    {
        RequireBorrow(place, isExclusive);
        RequireNotLive(reference);
        _live = _live.Add(reference.Index);
        var inherited = place.IsReferent && _loans.TryGetValue(place.Root.Index, out var loans) ? loans : [];
        var all = inherited.Add(new Loan(place, isExclusive));
        _loans = _loans.SetItem(reference.Index, all);
        if (reference == LocalId.Return)
        {
            RequireEscape(all);
        }
    }

    /// <summary>
    /// The loans of the reference arguments for parameters that are not scoped. The caller's own reference parameters only
    /// lend what they refer to.
    /// </summary>
    private ImmutableArray<Loan> Transferred(MirTerminator.Call call, MirMethod callee)
    {
        var loans = ImmutableArray.CreateBuilder<Loan>();
        for (int i = 0; i < call.Arguments.Length; i++)
        {
            var parameter = callee.Locals[i + 1];
            if (parameter.Type.IsReference && !parameter.IsScoped && call.Arguments[i] is MirOperand.Move { Source: var source })
            {
                bool isExclusive = parameter.Type.Kind == MirTypeKind.ExclusiveReference;
                loans.AddRange(_loans.TryGetValue(source.Index, out var held)
                    ? held.Select(l => l with { IsExclusive = l.IsExclusive && isExclusive })
                    : [new Loan(new Place(source).Referent(), isExclusive)]);
            }
        }

        return loans.ToImmutable();
    }

    /// <summary>
    /// The returned reference must lead to a place that outlives the method: one behind a reference parameter that is not
    /// scoped. A place behind a local reference is fine, because that reference holds the loans of where it comes from.
    /// </summary>
    private void RequireEscape(ImmutableArray<Loan> loans)
    {
        foreach (var loan in loans)
        {
            var root = _method.Locals[loan.Place.Root.Index];
            bool isBehindReference = loan.Place.IsReferent && root.Type.IsReference && root.Id != LocalId.Return;
            if (!isBehindReference || (root.Kind == MirLocalKind.Parameter && root.IsScoped))
            {
                Error($"returns a reference to {loan.Place}, which does not outlive the method");
            }
        }
    }

    private void Hold(MirRvalue.Hold hold, LocalId local)
    {
        RequireAccess(hold.Place, "hold of", isContent: true);
        foreach (var loan in _loans.Values.SelectMany(l => l).Where(l => l.IsExclusive && hold.Forbids(l.Place)))
        {
            Error($"hold of {hold.Place} conflicts with the loan of {loan.Place}");
        }

        RequireNotLive(local);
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

    /// <summary>
    /// Also forgets loans of places behind the local, which nothing can name any more. Whoever has one also has the loans that the local
    /// had. A parameter had none, because its loans belong to the caller, so <see cref="RequireEscape"/> still needs those of a scoped one.
    /// </summary>
    private void EndLoans(LocalId local)
    {
        _holds = _holds.Remove(local.Index);
        _loans = _loans.Remove(local.Index);
        if (_method.Locals[local.Index] is { Kind: MirLocalKind.Parameter, IsScoped: true })
        {
            return;
        }

        foreach (var (holder, loans) in _loans)
        {
            if (loans.Any(l => l.Place.Root == local))
            {
                _loans = _loans.SetItem(holder, loans.RemoveAll(l => l.Place.Root == local));
            }
        }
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

    private void RequireNotLive(LocalId local)
    {
        if (_live.Contains(local.Index))
        {
            Error($"binds {local}, which is still live");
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

    private IEnumerable<Loan> LoansOf(Place place) => _loans.IsEmpty ? [] : _loans.Values.SelectMany(l => l).Where(l => MayOverlap(l.Place, place));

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

    private void Error(string message)
    {
        if (_reported.Add($"{_where}: {message}"))
        {
            _errors.Add($"{_where}: {message}");
        }
    }

    private static string Format(IEnumerable<int> locals) => string.Join(", ", locals.Select(i => new LocalId(i)));
}
