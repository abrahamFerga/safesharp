using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

// What a reference borrows.
internal struct Loan
{
    public int Holder;
    public Place Place;
    public bool IsExclusive;
}

// An owner that must stay in its place, and the local that says so.
internal struct HeldPlace
{
    public int Holder;
    public Place Place;
}

// What is live and borrowed at one point of a method. All lists are sorted by local, and there is one entry for each: the
// owners with an object, the strings with a share and the references that are bound; the references with known loans, which
// parameters do not have; and the held places. The loans of one reference stand in the order in which it got them.
internal sealed class OwnershipState
{
    public List<int> Live = new();
    public List<int> Holders = new();
    public List<Loan> Loans = new();
    public List<HeldPlace> Holds = new();

    public OwnershipState Copy()
    {
        var copy = new OwnershipState();
        CopyTo(ref copy);
        return copy;
    }

    public void CopyTo(ref OwnershipState other)
    {
        other.Live.Clear();
        foreach (int local in Live)
        {
            other.Live.Add(local);
        }

        other.Holders.Clear();
        foreach (int local in Holders)
        {
            other.Holders.Add(local);
        }

        other.Loans.Clear();
        foreach (var loan in Loans)
        {
            other.Loans.Add(loan);
        }

        other.Holds.Clear();
        foreach (var hold in Holds)
        {
            other.Holds.Add(hold);
        }
    }

    // The position of a local in a sorted list, or -1 - p if it belongs to position p.
    private static int Find(in List<int> list, int local)
    {
        int low = 0;
        int high = list.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (list[middle] < local)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low < list.Count && list[low] == local ? low : -1 - low;
    }

    public bool IsLive(int local) => Find(in Live, local) >= 0;

    public void AddLive(int local)
    {
        int position = Find(in Live, local);
        if (position < 0)
        {
            Live.Insert(-1 - position, local);
        }
    }

    public void RemoveLive(int local)
    {
        int position = Find(in Live, local);
        if (position >= 0)
        {
            Live.RemoveAt(position);
        }
    }

    public bool HasLoans(int holder) => Find(in Holders, holder) >= 0;

    // Replaces the loans that the holder has.
    public void SetLoans(int holder, in List<Loan> loans)
    {
        RemoveLoans(holder, -1);
        int position = Find(in Holders, holder);
        if (position < 0)
        {
            Holders.Insert(-1 - position, holder);
        }

        int at = 0;
        while (at < Loans.Count && Loans[at].Holder < holder)
        {
            at++;
        }

        foreach (var loan in loans)
        {
            Loans.Insert(at, new Loan { Holder = holder, Place = loan.Place, IsExclusive = loan.IsExclusive });
            at++;
        }
    }

    // Removes the loans of a holder, and those of places that start with a local.
    private void RemoveLoans(int holder, int root)
    {
        int kept = 0;
        for (int i = 0; i < Loans.Count; i++)
        {
            var loan = Loans[i];
            if (loan.Holder != holder && loan.Place.Root != root)
            {
                Loans[kept] = loan;
                kept++;
            }
        }

        while (Loans.Count > kept)
        {
            Loans.RemoveAt(Loans.Count - 1);
        }
    }

    public void SetHold(int holder, Place place)
    {
        RemoveHold(holder);
        int at = 0;
        while (at < Holds.Count && Holds[at].Holder < holder)
        {
            at++;
        }

        Holds.Insert(at, new HeldPlace { Holder = holder, Place = place });
    }

    private void RemoveHold(int holder)
    {
        for (int i = 0; i < Holds.Count; i++)
        {
            if (Holds[i].Holder == holder)
            {
                Holds.RemoveAt(i);
                return;
            }
        }
    }

    // Also forgets loans of places behind the local, which nothing can name any more. Whoever has one also has the loans that the
    // local had. A parameter had none, because its loans belong to the caller, so RequireEscape still needs those of a scoped one.
    public void EndLoans(int local, bool isScoped)
    {
        RemoveHold(local);
        int position = Find(in Holders, local);
        if (position >= 0)
        {
            Holders.RemoveAt(position);
        }

        RemoveLoans(local, isScoped ? -1 : local);
    }

    public bool HasSameLive(in OwnershipState other) => IsSame(in Live, in other.Live);

    // Adds the loans that are active on another edge. Returns whether there was a new one. Holds need no comparison, because one
    // statement binds each of them.
    public bool Join(in OwnershipState other, in Mir mir)
    {
        bool hasChanged = false;
        foreach (int holder in other.Holders)
        {
            int position = Find(in Holders, holder);
            if (position < 0)
            {
                Holders.Insert(-1 - position, holder);
                hasChanged = true;
            }
        }

        foreach (var loan in other.Loans)
        {
            hasChanged |= Add(loan, in mir);
        }

        return hasChanged;
    }

    private bool Add(Loan loan, in Mir mir)
    {
        int at = 0;
        while (at < Loans.Count && Loans[at].Holder <= loan.Holder)
        {
            var known = Loans[at];
            if (known.Holder == loan.Holder && known.IsExclusive == loan.IsExclusive && mir.IsSamePlace(known.Place, loan.Place))
            {
                return false;
            }

            at++;
        }

        Loans.Insert(at, loan);
        return true;
    }

    // Removes the loans of a holder and returns them.
    public List<Loan> TakeLoans(int holder)
    {
        var taken = new List<Loan>();
        foreach (var loan in Loans)
        {
            if (loan.Holder == holder)
            {
                taken.Add(loan);
            }
        }

        RemoveLoans(holder, -1);
        return taken;
    }

    private static bool IsSame(in List<int> a, in List<int> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }

        return true;
    }

    public string LiveText()
    {
        var text = new StringBuilder();
        foreach (int local in Live)
        {
            text.Append(text.Length == 0 ? "_" : ", _").Append(local);
        }

        return text.ToString();
    }
}

// Checks that every owner and share of a string is released or given away exactly once, that references are only used while
// they are bound, and that no access violates a loan, like MirOwnershipVerifier.cs of the compiler.
internal sealed class OwnershipVerifier
{
    public List<string> Errors = new();
    private MethodInfo _method;
    private readonly Stack<Mir> _program = new();
    private int _block;

    // What was reported about this method, because a block can be visited more than once.
    private readonly HashSet<string> _reported = new();
    private OwnershipState _state = new();

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    private void Error(string message)
    {
        string error = $"{Code.Strings[_method.Name]} bb{_block}: {message}";
        if (_reported.Add(error))
        {
            Errors.Add(error);
        }
    }

    private string PlaceText(Place place)
    {
        var program = Code;
        return Names.OfPlace(in program, place);
    }

    private LocalInfo LocalOf(int local) => Code.Locals[_method.FirstLocal + local];

    private bool IsScoped(int local) => LocalOf(local).Kind == LocalKind.Parameter && LocalOf(local).IsScoped;

    private bool IsTracked(int local) => Code.IsReleased(LocalOf(local).Type) || Code.IsLoan(LocalOf(local).Type);

    // Requires a method whose structure and types have been verified.
    public void Verify(MethodInfo method)
    {
        _method = method;
        _reported.Clear();
        bool hasTracked = false;
        for (int i = 0; i < method.LocalCount; i++)
        {
            hasTracked |= IsTracked(i);
        }

        if (!hasTracked)
        {
            return;
        }

        var entry = new OwnershipState();
        for (int i = 1; i <= method.ParameterCount; i++)
        {
            if (IsTracked(i))
            {
                entry.Live.Add(i);
            }
        }

        var atEntry = new OwnershipState?[method.BlockCount];
        atEntry[0] = entry;
        var pending = new Stack<int>();
        pending.Push(0);
        while (pending.TryPop(out int index))
        {
            atEntry[index]!.CopyTo(ref _state);
            _block = index;
            var block = Code.Blocks[method.FirstBlock + index];
            Visit(block);
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                int next = Mir.Successor(block, i);
                if (atEntry[next] == null)
                {
                    atEntry[next] = _state.Copy();
                    pending.Push(next);
                }
                else if (!atEntry[next]!.HasSameLive(in _state))
                {
                    Error($"live owners and references [{_state.LiveText()}] do not match [{atEntry[next]!.LiveText()}] expected by bb{next}");
                }
                else if (JoinLoans(ref atEntry[next]))
                {
                    pending.Push(next);
                }
            }
        }
    }

    private bool JoinLoans(ref OwnershipState? expected)
    {
        var program = Code;
        return expected != null && expected.Join(in _state, in program);
    }

    private void Visit(Block block)
    {
        for (int i = 0; i < block.StatementCount; i++)
        {
            Visit(Code.Statements[block.FirstStatement + i]);
        }

        switch (block.Kind)
        {
            case TerminatorKind.CondBranch:
                VisitOperands(block.FirstOperand, 1);
                break;
            case TerminatorKind.Call:
                VisitCall(block);
                break;
            case TerminatorKind.Return:
                if (Code.IsReleased(_method.ReturnType) || Code.IsReference(_method.ReturnType))
                {
                    Consume(0, "return of");
                }

                if (Code.IsReference(_method.ReturnType))
                {
                    _state.EndLoans(0, false);
                }

                if (_state.Live.Count > 0)
                {
                    Error($"returns without ending [{_state.LiveText()}]");
                }

                break;
        }
    }

    private void Visit(Statement statement)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                switch (statement.Value.Kind)
                {
                    case RvalueKind.Borrow:
                    case RvalueKind.BorrowRange:
                        VisitOperands(statement.Value.FirstOperand, statement.Value.OperandCount);
                        Borrow(statement.Value.Place, statement.Value.Flag, statement.Place.Root);
                        break;
                    case RvalueKind.Hold:
                        Hold(statement.Value.Place, statement.Place.Root);
                        break;
                    case RvalueKind.LendNull:
                    case RvalueKind.ConstSlice:
                        // The place that always holds null belongs to nobody, and nobody can change constant elements.
                        RequireNotLive(statement.Place.Root);
                        _state.AddLive(statement.Place.Root);
                        var none = new List<Loan>();
                        _state.SetLoans(statement.Place.Root, in none);
                        break;
                    default:
                        Visit(statement.Value);
                        Write(statement.Place);
                        break;
                }

                break;
            case StatementKind.Replace:
                VisitOperands(statement.Value.FirstOperand, 1);
                Write(statement.Place);
                break;
            case StatementKind.Check:
                Read(statement.Place, "check of");
                break;
            case StatementKind.Rebind:
                RequireBorrow(statement.Place, Code.KindOf(LocalOf(statement.Local).Type) == TypeKind.ExclusiveReference);
                break;
            case StatementKind.Write:
                VisitOperands(statement.Value.FirstOperand, statement.Value.OperandCount);
                break;
            case StatementKind.WriteLineEnd:
                break;
            case StatementKind.Split:
                VisitOperands(statement.Value.FirstOperand, 1);
                Borrow(statement.Place, true, statement.Local);

                // The second half has no element of the first one, so only this loan does not matter to it.
                var first = _state.TakeLoans(statement.Local);
                Borrow(statement.Place, true, statement.Value.Code);
                _state.SetLoans(statement.Local, in first);
                break;
            case StatementKind.StorageDead:
                // Something can still be borrowed through a reference that ends, because it holds the same loans.
                RequireLive(statement.Local, "end of");
                RequireNoHold(Mir.Whole(statement.Local), "end of");
                _state.RemoveLive(statement.Local);
                _state.EndLoans(statement.Local, IsScoped(statement.Local));
                break;
            case StatementKind.Drop:
                Consume(statement.Local, "drop of");
                break;
            case StatementKind.Close:
                Consume(statement.Local, "close of");
                break;
        }
    }

    private void VisitCall(Block call)
    {
        VisitOperands(call.FirstOperand, call.OperandCount);

        // A returned reference refers to something that one of the references that are not scoped lends.
        var callee = Code.Methods[call.Callee];
        bool isReference = Code.IsReference(callee.ReturnType);
        var returned = new List<Loan>();
        if (isReference)
        {
            AddTransferred(call, callee, ref returned);
        }

        // Ended only now, because the loans of all arguments last until the call returns.
        for (int i = 0; i < call.OperandCount; i++)
        {
            var argument = Code.Operands[call.FirstOperand + i];
            if (argument.Kind == OperandKind.Move)
            {
                _state.EndLoans(argument.Place.Root, IsScoped(argument.Place.Root));
            }
        }

        if (call.HasDestination && isReference)
        {
            RequireNotLive(call.Destination.Root);
            _state.AddLive(call.Destination.Root);
            _state.SetLoans(call.Destination.Root, in returned);
        }
        else if (call.HasDestination)
        {
            Write(call.Destination);
        }
    }

    private void Visit(Rvalue value)
    {
        switch (value.Kind)
        {
            case RvalueKind.Join:
                for (int i = 0; i < value.PieceCount; i++)
                {
                    var piece = Code.Pieces[value.FirstPiece + i];
                    if (piece.Kind != PieceKind.Value)
                    {
                        Read(piece.Characters, "read of");
                    }

                    VisitOperands(piece.FirstOperand, piece.OperandCount);
                }

                break;
            case RvalueKind.Share:
                Read(value.Place, "share of");
                break;
            case RvalueKind.LengthOf:
                if (value.Place.Count == 1 && Code.IsReferent(value.Place) && Code.IsSpan(LocalOf(value.Place.Root).Type))
                {
                    RequireLive(value.Place.Root, "length of"); // It is in the span, not in what the span lends.
                    break;
                }

                Read(value.Place, "length of");
                break;
            case RvalueKind.Take:
                RequireAccess(value.Place, "move from", true);
                RequireNoLoan(value.Place, "move from");
                break;
            case RvalueKind.IsNull:
            case RvalueKind.IsClass:
            case RvalueKind.OpenFile:
                Read(value.Place, "read of");
                break;
            case RvalueKind.Wrap:
            case RvalueKind.Unwrap:
            case RvalueKind.Upcast:
            case RvalueKind.Downcast:
                Consume(value.Place.Root, "move from");
                break;
            case RvalueKind.Transfer:
                VisitOperands(value.FirstOperand, value.OperandCount);
                if (value.Flag)
                {
                    Read(value.Place, "read of");
                }
                else
                {
                    RequireAccess(value.Place, "write to", true);
                    RequireNoLoan(value.Place, "write to");
                }

                break;
            default:
                VisitOperands(value.FirstOperand, value.OperandCount);
                break;
        }
    }

    private void VisitOperands(int first, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = Code.Operands[first + i];
            if (operand.Kind == OperandKind.Move)
            {
                Consume(operand.Place.Root, "move from");
            }
            else if (operand.Kind == OperandKind.Copy)
            {
                Read(operand.Place, "read of");
            }
        }
    }

    private void Read(Place place, string what)
    {
        RequireAccess(place, what, true);
        for (int i = 0; i < _state.Loans.Count; i++)
        {
            var loan = _state.Loans[i];
            if (loan.IsExclusive && MayOverlap(loan.Place, place))
            {
                Error($"{what} {PlaceText(place)} during an exclusive loan of {PlaceText(loan.Place)}");
            }
        }
    }

    private void Write(Place place)
    {
        RequireAccess(place, "write to", place.Count > 0);
        RequireNoLoan(place, "write to");
        if (place.Count == 0 && Code.IsReleased(LocalOf(place.Root).Type))
        {
            if (_state.IsLive(place.Root))
            {
                Error($"assignment to live owner _{place.Root}");
            }

            _state.AddLive(place.Root);
        }
    }

    private void Borrow(Place place, bool isExclusive, int reference)
    {
        RequireBorrow(place, isExclusive);
        RequireNotLive(reference);
        _state.AddLive(reference);
        var all = new List<Loan>();
        if (Code.IsReferent(place))
        {
            AddLoansOf(place.Root, true, ref all);
        }

        all.Add(new Loan { Place = place, IsExclusive = isExclusive });
        _state.SetLoans(reference, in all);
        if (reference == 0)
        {
            RequireEscape(in all);
        }
    }

    // Adds the loans that a reference has, all shared if not isExclusive.
    private void AddLoansOf(int holder, bool isExclusive, ref List<Loan> loans)
    {
        foreach (var loan in _state.Loans)
        {
            if (loan.Holder == holder)
            {
                loans.Add(new Loan { Place = loan.Place, IsExclusive = loan.IsExclusive && isExclusive });
            }
        }
    }

    // The loans of the arguments for reference parameters that are not scoped. The reference parameters of this method only lend
    // what they refer to.
    private void AddTransferred(Block call, MethodInfo callee, ref List<Loan> loans)
    {
        for (int i = 0; i < call.OperandCount; i++)
        {
            var parameter = Code.Locals[callee.FirstLocal + 1 + i];
            var argument = Code.Operands[call.FirstOperand + i];
            if (!Code.IsReference(parameter.Type) || parameter.IsScoped || argument.Kind != OperandKind.Move)
            {
                continue;
            }

            bool isExclusive = Code.KindOf(parameter.Type) == TypeKind.ExclusiveReference;
            if (_state.HasLoans(argument.Place.Root))
            {
                AddLoansOf(argument.Place.Root, isExclusive, ref loans);
            }
            else
            {
                loans.Add(new Loan { Place = Mir.Behind(argument.Place.Root), IsExclusive = isExclusive });
            }
        }
    }

    // The returned reference must lead to a place that outlives the method: one behind a reference parameter that is not scoped.
    private void RequireEscape(in List<Loan> loans)
    {
        for (int i = 0; i < loans.Count; i++)
        {
            var place = loans[i].Place;
            var root = LocalOf(place.Root);
            bool isBehindReference = Code.IsReferent(place) && Code.IsReference(root.Type) && place.Root != 0;
            if (!isBehindReference || IsScoped(place.Root))
            {
                Error($"returns a reference to {PlaceText(place)}, which does not outlive the method");
            }
        }
    }

    private bool Forbids(Place held, Place changed) => Code.MayBeWithin(held, Code.WithoutNonNull(changed));

    private void Hold(Place place, int local)
    {
        RequireAccess(place, "hold of", true);
        for (int i = 0; i < _state.Loans.Count; i++)
        {
            var loan = _state.Loans[i];
            if (loan.IsExclusive && Forbids(place, loan.Place))
            {
                Error($"hold of {PlaceText(place)} conflicts with the loan of {PlaceText(loan.Place)}");
            }
        }

        RequireNotLive(local);
        _state.AddLive(local);
        _state.SetHold(local, place);
    }

    private void RequireBorrow(Place place, bool isExclusive)
    {
        RequireAccess(place, "borrow of", true);
        if (isExclusive)
        {
            RequireNoHold(place, "exclusive borrow of");
        }

        for (int i = 0; i < _state.Loans.Count; i++)
        {
            var loan = _state.Loans[i];
            if ((loan.IsExclusive || isExclusive) && MayOverlap(loan.Place, place))
            {
                Error($"loan of {PlaceText(place)} conflicts with the one of {PlaceText(loan.Place)}");
            }
        }
    }

    private void Consume(int local, string what)
    {
        RequireLive(local, what);
        RequireNoLoan(Mir.Whole(local), what);
        _state.RemoveLive(local);
    }

    // Only assigning a whole variable does not need a content that is already there.
    private void RequireAccess(Place place, string what, bool isContent)
    {
        for (int i = 0; i < place.Count; i++)
        {
            var projection = Code.Projections[place.First + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                Read(Mir.Whole(projection.Id), "index by");
            }
        }

        if (isContent && IsTracked(place.Root))
        {
            RequireLive(place.Root, what);
        }
    }

    private void RequireLive(int local, string what)
    {
        if (!_state.IsLive(local))
        {
            Error($"{what} _{local}, which is not live");
        }
    }

    private void RequireNotLive(int local)
    {
        if (_state.IsLive(local))
        {
            Error($"binds _{local}, which is still live");
        }
    }

    private void RequireNoHold(Place place, string what)
    {
        for (int i = 0; i < _state.Holds.Count; i++)
        {
            var hold = _state.Holds[i];
            if (Forbids(hold.Place, place))
            {
                Error($"{what} {PlaceText(place)} during a hold of {PlaceText(hold.Place)}");
            }
        }
    }

    private void RequireNoLoan(Place place, string what)
    {
        RequireNoHold(place, what);
        for (int i = 0; i < _state.Loans.Count; i++)
        {
            var loan = _state.Loans[i];
            if (MayOverlap(loan.Place, place))
            {
                Error($"{what} {PlaceText(place)} during a loan of {PlaceText(loan.Place)}");
            }
        }
    }

    // Two places are separate only if they go through different fields of the same object.
    private bool MayOverlap(Place a, Place b)
    {
        if (a.Root != b.Root)
        {
            return false;
        }

        for (int i = 0; i < a.Count && i < b.Count; i++)
        {
            var first = Code.Projections[a.First + i];
            var second = Code.Projections[b.First + i];
            if (first.Kind == ProjectionKind.Field && second.Kind == ProjectionKind.Field && first.Id != second.Id)
            {
                return false;
            }
        }

        return true;
    }
}
