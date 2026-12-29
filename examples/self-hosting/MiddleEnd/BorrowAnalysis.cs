using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// A loan that a reference holds.
internal struct ActiveLoan
{
    public Place Place;
    public bool IsShared;

    // The local that keeps the loan active.
    public int Holder;

    // The local that the loan was made for. References that are derived from it hold the loan as well.
    public int Origin;
    public int Span;

    // For a loan that only keeps an owner in its place. It is also shared.
    public bool IsHold;
}

// The loans that are active at one point. The order groups the loans of one variable and puts exclusive ones first. Several
// statements can bind a span, so its loans can differ only in their places or in where they start, see ADR-0050.
internal sealed class LoanSet
{
    public List<ActiveLoan> Loans = new();

    public LoanSet Copy()
    {
        var copy = new LoanSet();
        CopyTo(ref copy);
        return copy;
    }

    public void CopyTo(ref LoanSet other)
    {
        other.Loans.Clear();
        foreach (var loan in Loans)
        {
            other.Loans.Add(loan);
        }
    }

    private static int Compare(int a, int b) => a == b ? 0 : a < b ? -1 : 1;

    private static int Compare(ActiveLoan a, ActiveLoan b, in Mir mir)
    {
        if (a.Place.Root != b.Place.Root)
        {
            return a.Place.Root < b.Place.Root ? -1 : 1;
        }

        if (a.IsShared != b.IsShared)
        {
            return a.IsShared ? 1 : -1;
        }

        if (a.Holder != b.Holder)
        {
            return a.Holder < b.Holder ? -1 : 1;
        }

        int order = a.Origin == b.Origin ? Compare(a.Place.Count, b.Place.Count) : Compare(a.Origin, b.Origin);
        for (int i = 0; order == 0 && i < a.Place.Count; i++)
        {
            var first = mir.Projections[a.Place.First + i];
            var second = mir.Projections[b.Place.First + i];
            order = first.Kind == second.Kind ? Compare(first.Id, second.Id) : Compare((int)first.Kind, (int)second.Kind);
        }

        if (order != 0 || a.Span == b.Span || a.Span < 0 || b.Span < 0)
        {
            return order != 0 ? order : Compare(a.Span < 0 ? 0 : 1, b.Span < 0 ? 0 : 1);
        }

        var from = mir.Spans[a.Span];
        var to = mir.Spans[b.Span];
        order = from.StartLine == to.StartLine ? Compare(from.StartColumn, to.StartColumn) : Compare(from.StartLine, to.StartLine);
        return order != 0 ? order : from.EndLine == to.EndLine ? Compare(from.EndColumn, to.EndColumn) : Compare(from.EndLine, to.EndLine);
    }

    // Returns whether there was no such loan.
    public bool Add(ActiveLoan loan, in Mir mir)
    {
        int at = Loans.Count;
        while (at > 0 && Compare(Loans[at - 1], loan, in mir) >= 0)
        {
            at--;
        }

        if (at < Loans.Count && Compare(Loans[at], loan, in mir) == 0)
        {
            return false;
        }

        Loans.Insert(at, loan);
        return true;
    }

    // A loan that is active on some path may be active after the join. Returns whether anything has changed.
    public bool Join(in LoanSet other, in Mir mir)
    {
        bool hasChanged = false;
        foreach (var loan in other.Loans)
        {
            hasChanged |= Add(loan, in mir);
        }

        return hasChanged;
    }
}

// Computes which loans are active at every point, and reports every access that they do not permit: BorrowAnalysis.cs of the
// compiler, and ADR-0009 and ADR-0025.
internal sealed class BorrowAnalysis
{
    public List<Diagnostic> Diagnostics = new();
    private readonly Stack<Mir> _program = new();
    private MethodInfo _method;
    private LoanSet _active = new();

    // The position of the visited statement, for reports.
    private int _block;
    private int _statement;
    private bool _isReporting;

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    // Requires a program without errors in its structure, in which ReferenceLiveness has marked the ends of the references.
    public void Run()
    {
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            var method = Code.Methods[i];
            _method = method;
            if (HasLoans())
            {
                RunMethod();
            }
        }
    }

    private bool HasLoans()
    {
        if (Code.IsReference(_method.ReturnType))
        {
            return true;
        }

        for (int i = _method.ParameterCount + 1; i < _method.LocalCount; i++)
        {
            if (Code.IsLoan(LocalOf(i).Type))
            {
                return true;
            }
        }

        return false;
    }

    private LocalInfo LocalOf(int local) => Code.Locals[_method.FirstLocal + local];

    private void RunMethod()
    {
        _isReporting = false;
        var atEntry = new LoanSet?[_method.BlockCount];
        atEntry[0] = new LoanSet();
        Solve(ref atEntry);
        _isReporting = true;
        for (int i = 0; i < _method.BlockCount; i++)
        {
            _block = i;
            atEntry[i]!.CopyTo(ref _active);
            var block = Code.Blocks[_method.FirstBlock + i];
            Visit(block);
        }
    }

    private void Solve(ref LoanSet?[] atEntry)
    {
        var program = _program.Peek();
        var pending = new WorkList(in program, _method);
        while (pending.TryTake(out int index))
        {
            var block = Code.Blocks[_method.FirstBlock + index];
            atEntry[index]!.CopyTo(ref _active);
            Visit(block);
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                int next = Mir.Successor(block, i);
                if (Merge(ref atEntry[next]))
                {
                    pending.Add(next);
                }
            }
        }
    }

    private bool Merge(ref LoanSet? target)
    {
        if (target == null)
        {
            target = _active.Copy();
            return true;
        }

        var program = _program.Peek();
        return target.Join(in _active, in program);
    }

    private void Activate(ActiveLoan loan)
    {
        var program = _program.Peek();
        _active.Add(loan, in program);
    }

    private void Visit(Block block)
    {
        for (int i = 0; i < block.StatementCount; i++)
        {
            _statement = i;
            var statement = Code.Statements[block.FirstStatement + i];
            Visit(statement);
        }

        _statement = block.StatementCount;
        ReadOperands(block.FirstOperand, block.OperandCount, block.Kind == TerminatorKind.Call ? block.Span : -1);
        if (block.Kind != TerminatorKind.Call)
        {
            return;
        }

        // All loans of a call last until it returns. The result is stored after that, and a returned reference keeps the loans
        // of the references that it can come from.
        var returned = new List<ActiveLoan>();
        if (block.HasDestination)
        {
            FindTransferred(block, ref returned);
        }

        for (int i = 0; i < block.OperandCount; i++)
        {
            var argument = Code.Operands[block.FirstOperand + i];
            if (argument.Kind == OperandKind.Move)
            {
                EndLoans(argument.Place.Root);
            }
        }

        if (block.HasDestination)
        {
            Write(block.Destination, block.Span);
        }

        foreach (var loan in returned)
        {
            Activate(loan);
        }
    }

    private void Visit(Statement statement)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                VisitAssign(statement);
                break;

            case StatementKind.Replace:
                ReadOperands(statement.Value.FirstOperand, 1, statement.Span);
                Write(statement.Place, statement.Span);
                break;

            case StatementKind.Check:
                Read(statement.Place, statement.Span);
                break;

            case StatementKind.Rebind:
                CheckBorrow(statement.Place, Code.KindOf(LocalOf(statement.Local).Type) == TypeKind.ExclusiveReference, statement.Span);
                break;

            case StatementKind.Split:
                ReadOperands(statement.Value.FirstOperand, 1, statement.Span);
                CheckBorrow(statement.Place, true, statement.Span);
                Bind(statement.Local, statement.Place, true, statement.Span);
                Bind(statement.Value.Code, statement.Place, true, statement.Span);
                break;

            case StatementKind.Write:
                ReadOperands(statement.Value.FirstOperand, statement.Value.OperandCount, -1);
                break;

            case StatementKind.StorageDead:
                CheckEnd(statement.Local);
                EndLoans(statement.Local);
                break;

            case StatementKind.Close:
                int lent = FindLoan(Mir.Whole(statement.Local));
                if (lent >= 0)
                {
                    Report(Codes.MoveWhileBorrowed, Mir.Whole(statement.Local), "cannot be closed", _active.Loans[lent], statement.Span);
                }

                break;
        }
    }

    private void VisitAssign(Statement assign)
    {
        int destination = assign.Place.Root;
        var place = assign.Value.Place;
        if (assign.Value.Kind is RvalueKind.Borrow or RvalueKind.BorrowRange)
        {
            ReadOperands(assign.Value.FirstOperand, assign.Value.OperandCount, assign.Span);
            CheckBorrow(place, assign.Value.Flag, assign.Span);
            Bind(destination, place, assign.Value.Flag, assign.Span);
            if (destination == 0)
            {
                CheckEscape(place, assign.Span);
            }
        }
        else if (assign.Value.Kind == RvalueKind.Hold)
        {
            var hold = new ActiveLoan { Place = place, IsShared = true, Holder = destination, Origin = destination, Span = assign.Span, IsHold = true };
            for (int i = 0; i < _active.Loans.Count; i++)
            {
                var exclusive = _active.Loans[i];
                if (!exclusive.IsShared && IsForbidden(hold, exclusive.Place))
                {
                    Report(Codes.AccessWhileBorrowed, place, "cannot be read", exclusive, assign.Span);
                    break;
                }
            }

            Activate(hold);
        }
        else
        {
            Read(assign.Value, assign.Span);
            Write(assign.Place, assign.Span);
        }
    }

    // Whether the owner that a hold keeps in its place would move with a change of another place.
    private bool IsForbidden(ActiveLoan hold, Place changed) => Code.MayBeWithin(hold.Place, Code.WithoutNonNull(changed));

    // Whether the two places can share memory. Different fields of the same object cannot, whatever comes after them.
    // Different indexes can be equal. If the loan only keeps an owner in its place, the memory is that of the owner.
    private bool Overlaps(ActiveLoan loan, Place other)
    {
        if (loan.Place.Root != other.Root || (loan.IsHold && !IsForbidden(loan, other)))
        {
            return false;
        }

        for (int i = 0; i < loan.Place.Count && i < other.Count; i++)
        {
            var a = Code.Projections[loan.Place.First + i];
            var b = Code.Projections[other.First + i];
            if (a.Kind == ProjectionKind.Field && b.Kind == ProjectionKind.Field && a.Id != b.Id)
            {
                return false;
            }
        }

        return true;
    }

    // The position of an exclusive loan that overlaps the place if there is one, otherwise of any loan that does, or -1.
    private int FindLoan(Place place)
    {
        for (int i = 0; i < _active.Loans.Count; i++)
        {
            if (Overlaps(_active.Loans[i], place))
            {
                return i;
            }
        }

        return -1;
    }

    private void CheckBorrow(Place place, bool isExclusive, int span)
    {
        ReadIndexes(place, span);
        int position = FindLoan(place);
        if (position >= 0 && (isExclusive || !_active.Loans[position].IsShared))
        {
            Report(Codes.ConflictingBorrow, place, $"cannot be borrowed {(isExclusive ? "exclusively" : "again")}", _active.Loans[position], span);
        }
    }

    private void Read(Rvalue value, int span)
    {
        for (int i = 0; i < value.PieceCount; i++)
        {
            var piece = Code.Pieces[value.FirstPiece + i];
            if (piece.Kind != PieceKind.Value)
            {
                Read(piece.Characters, span);
            }

            ReadOperands(piece.FirstOperand, piece.OperandCount, span);
        }

        ReadOperands(value.FirstOperand, value.OperandCount, span);
        if (value.Kind == RvalueKind.Take)
        {
            Move(value.Place, span);
        }
        else if (value.Kind is RvalueKind.Wrap or RvalueKind.Unwrap or RvalueKind.Upcast or RvalueKind.Downcast)
        {
            Move(Mir.Whole(value.Place.Root), span);
        }
        else if (value.Kind == RvalueKind.Transfer && !value.Flag)
        {
            Write(value.Place, span);
        }
        else if (Places.HasPlace(value.Kind) && !IsLengthOfSpan(value))
        {
            Read(value.Place, span);
        }
    }

    // It is in the span, not in what the span lends.
    private bool IsLengthOfSpan(Rvalue value) => value.Kind == RvalueKind.LengthOf
        && value.Place.Count == 1 && Code.IsReferent(value.Place) && Code.IsSpan(LocalOf(value.Place.Root).Type);

    private void ReadOperands(int first, int count, int span)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = Code.Operands[first + i];
            if (operand.Kind == OperandKind.Copy)
            {
                Read(operand.Place, span);
            }
            else if (operand.Kind == OperandKind.Move)
            {
                Move(Mir.Whole(operand.Place.Root), span);
            }
        }
    }

    private void Move(Place source, int span)
    {
        int position = FindLoan(source);
        if (position >= 0)
        {
            Report(Codes.MoveWhileBorrowed, source, "cannot be moved", _active.Loans[position], span);
        }
    }

    private void Read(Place place, int span)
    {
        ReadIndexes(place, span);
        int position = FindLoan(place);
        if (position >= 0 && !_active.Loans[position].IsShared)
        {
            Report(Codes.AccessWhileBorrowed, place, "cannot be read", _active.Loans[position], span);
        }
    }

    private void ReadIndexes(Place place, int span)
    {
        for (int i = 0; i < place.Count; i++)
        {
            var projection = Code.Projections[place.First + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                Read(Mir.Whole(projection.Id), span);
            }
        }
    }

    private void Write(Place destination, int span)
    {
        ReadIndexes(destination, span);
        int position = FindLoan(destination);
        if (position >= 0)
        {
            Report(Codes.AccessWhileBorrowed, destination, "cannot be assigned", _active.Loans[position], span);
        }
    }

    // A reference holds the loan of its place, and every loan of the reference that leads there.
    private void Bind(int reference, Place place, bool isExclusive, int span)
    {
        var added = new List<ActiveLoan>();
        if (Code.IsReferent(place))
        {
            foreach (var loan in _active.Loans)
            {
                if (loan.Holder == place.Root)
                {
                    var inherited = loan;
                    inherited.Holder = reference;
                    added.Add(inherited);
                }
            }
        }

        added.Add(new ActiveLoan { Place = place, IsShared = !isExclusive, Holder = reference, Origin = reference, Span = span });
        foreach (var loan in added)
        {
            Activate(loan);
        }
    }

    // For a call that returns a reference: the loans of the arguments for reference parameters that are not scoped, now held by
    // the result, see ADR-0025.
    private void FindTransferred(Block call, ref List<ActiveLoan> returned)
    {
        var callee = Code.Methods[call.Callee];
        if (!Code.IsReference(callee.ReturnType))
        {
            return;
        }

        for (int i = 0; i < call.OperandCount; i++)
        {
            var argument = Code.Operands[call.FirstOperand + i];
            var parameter = Code.Locals[callee.FirstLocal + i + 1];
            if (argument.Kind != OperandKind.Move || !Code.IsReference(parameter.Type) || parameter.IsScoped)
            {
                continue;
            }

            bool isShared = Code.KindOf(parameter.Type) == TypeKind.SharedReference;
            var source = LocalOf(argument.Place.Root);
            if (source.Kind == LocalKind.Parameter)
            {
                // It only lends what it refers to.
                isShared |= Code.KindOf(source.Type) == TypeKind.SharedReference;
                returned.Add(new ActiveLoan { Place = Mir.Behind(argument.Place.Root), IsShared = isShared, Holder = call.Destination.Root, Origin = argument.Place.Root, Span = call.Span });
                continue;
            }

            foreach (var loan in _active.Loans)
            {
                if (loan.Holder == argument.Place.Root)
                {
                    var kept = loan;
                    kept.Holder = call.Destination.Root;
                    kept.IsShared |= isShared;
                    returned.Add(kept);
                }
            }
        }
    }

    // The returned reference may only lead to places behind reference parameters that are not scoped, because only these outlive
    // the method. The reference holds the loans of every reference on the way, so these are all of its roots.
    private void CheckEscape(Place returned, int span)
    {
        for (int i = 0; i < _active.Loans.Count; i++)
        {
            var loan = _active.Loans[i];
            if (loan.Holder != 0)
            {
                continue;
            }

            var root = LocalOf(loan.Place.Root);
            bool isScoped = root.Kind == LocalKind.Parameter && root.IsScoped;
            if (Code.IsReferent(loan.Place) && Code.IsReference(root.Type) && loan.Place.Root != 0 && !isScoped)
            {
                continue;
            }

            if (_isReporting)
            {
                bool isLent = Code.Types[LocalOf(0).Type].IsLent;
                string reason = $"it is in a temporary {(Code.IsOwner(root.Type) || Code.IsSharedObject(root.Type) ? "object" : "value")} that belongs to the method and ends with it";
                if (root.Name >= 0 || isScoped)
                {
                    string name = root.Name >= 0 ? Code.Strings[root.Name] : "";
                    reason = isScoped && name == "this" ? "C# lends 'this' to a method of a struct only for the call; a static method that takes the struct with 'in' or 'ref' can do it"
                        : isScoped ? $"the caller lends '{name}' only for the call: the parameter is scoped" : $"'{name}' belongs to the method and ends with it";
                }

                string subject = Describe(returned) ?? (isLent ? "this object" : "this place");
                AddReport(
                    Codes.EscapingReference,
                    isLent ? $"{subject} cannot be lent to the caller, because {reason}" : $"{subject} cannot be returned by reference, because {reason}",
                    span);
            }

            return;
        }
    }

    // A variable that is assigned a span can live longer than what the span refers to, see ADR-0050. This reports the loan, because
    // the end of a block has no operation in C#. CheckEscape reports a returned one.
    private void CheckEnd(int ended)
    {
        var local = LocalOf(ended);
        int position = 0;
        while (position < _active.Loans.Count && (_active.Loans[position].Holder == 0 || !Code.IsSpan(LocalOf(_active.Loans[position].Holder).Type) || !Overlaps(_active.Loans[position], Mir.Whole(ended))))
        {
            position++;
        }

        if (Code.IsLoan(local.Type) || position == _active.Loans.Count)
        {
            return;
        }

        // This is the error. The next round of a loop has a new owner, which would give another one.
        var loan = _active.Loans[position];
        for (int i = _active.Loans.Count - 1; i >= position; i--)
        {
            var other = _active.Loans[i];
            if (other.Holder != 0 && Code.IsSpan(LocalOf(other.Holder).Type) && Overlaps(other, Mir.Whole(ended)))
            {
                _active.Loans.RemoveAt(i);
            }
        }

        if (!_isReporting)
        {
            return;
        }

        foreach (var known in Diagnostics)
        {
            if (known.Code == Codes.EscapingReference && known.Method == _method.Id && Code.IsSameSpan(known.Span, loan.Span))
            {
                return;
            }
        }

        string kind = Code.IsText(local.Type) ? "string" : Code.KindOf(local.Type) == TypeKind.Array ? "array" : "object";
        string reason = Reason(loan.Holder);
        string message = $"the new {kind} is freed at the end of the block, but the loan that starts here {reason}; put it into a variable outside of the block";
        if (local.Name >= 0)
        {
            string name = Code.Strings[local.Name];
            message = $"'{name}' is freed at the end of its block, but the loan that starts here {reason}; declare '{name}' outside of the block";
        }

        AddReport(Codes.EscapingReference, message, loan.Span);
    }

    // Ends the loans that a local holds. Loans of places behind it are over as well, because nothing can use the local any more.
    // What is derived from it has all of its loans. Those of a scoped parameter stay, because it has no loans itself, and
    // CheckEscape has to find where the reference leads.
    private void EndLoans(int local)
    {
        bool isScoped = LocalOf(local).Kind == LocalKind.Parameter && LocalOf(local).IsScoped;
        for (int i = _active.Loans.Count - 1; i >= 0; i--)
        {
            var loan = _active.Loans[i];
            if (loan.Holder == local || (!isScoped && loan.Place.Root == local && Code.IsReferent(loan.Place)))
            {
                _active.Loans.RemoveAt(i);
            }
        }
    }

    // The place as C# writes it, in quotes, or null.
    private string? Describe(Place place)
    {
        var program = _program.Peek();
        string? text = Places.Describe(in program, _method, place);
        return text == null ? null : $"'{text}'";
    }

    private void Report(string code, Place accessed, string problem, ActiveLoan loan, int span)
    {
        if (!_isReporting)
        {
            return;
        }

        string name = Describe(accessed) ?? "this place";
        string? borrowed = Describe(loan.Place);
        string origin = Code.Position(loan.Span);
        if (loan.IsHold)
        {
            string elements = MayBeOtherElement(loan.Place, accessed) ? "; the compiler does not tell elements apart by their indexes" : "";
            AddReport(
                code,
                $"{name} {problem}; C# has already loaded {borrowed ?? "the object"} at {origin}, so it must stay in its place until the assignment, call or index that needs it{elements}",
                span);
            return;
        }

        string kind = loan.IsShared ? "shared" : "exclusive";
        string of = borrowed == null || borrowed == name ? "" : $" of {borrowed}";
        AddReport(code, $"{name} {problem}; the {kind} loan{of} from {origin} {Reason(loan.Holder)}", span);
    }

    private void AddReport(string code, string message, int span) =>
        Diagnostics.Add(new Diagnostic { Code = code, Message = message, Method = _method.Id, Span = span });

    // Whether a hold conflicts with an access only because two indexes are not known to be equal, as in
    // a[0]!.Next = Take(ref a[1]);. Only then does the message name the indexes.
    private bool MayBeOtherElement(Place held, Place accessed)
    {
        var changed = Code.WithoutNonNull(accessed);
        for (int i = 0; i < held.Count && i < changed.Count; i++)
        {
            var a = Code.Projections[held.First + i];
            var b = Code.Projections[changed.First + i];
            if (a.Kind == ProjectionKind.Index && b.Kind == ProjectionKind.Index && !IsSameIndex(a.Id, b.Id))
            {
                return true;
            }
        }

        return false;
    }

    // Whether two indexes are written the same: the same constant, as for a[0] twice, or the same variable, as for a[i] twice.
    // Only the message depends on this, so it does not matter that the variable can change between.
    private bool IsSameIndex(int first, int second)
    {
        if (first == second)
        {
            return true;
        }

        if (!TryFindSource(first, out var a) || !TryFindSource(second, out var b) || a.Kind != b.Kind)
        {
            return false;
        }

        return a.Kind == OperandKind.Copy ? a.Place.Root == b.Place.Root : a.Type == b.Type && a.Value == b.Value;
    }

    // The constant or variable that a temporary index copies, which is all that it is assigned.
    private bool TryFindSource(int local, out Operand source)
    {
        source = new Operand();
        int count = 0;
        var only = new Statement();
        for (int i = 0; i < _method.BlockCount; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            if (block.Kind == TerminatorKind.Call && block.HasDestination && block.Destination.Root == local)
            {
                return false;
            }

            for (int n = 0; n < block.StatementCount; n++)
            {
                var statement = Code.Statements[block.FirstStatement + n];
                if (statement.Kind == StatementKind.Assign && statement.Place.Root == local)
                {
                    only = statement;
                    count++;
                }
            }
        }

        if (LocalOf(local).Name >= 0 || count != 1 || only.Place.Count > 0 || only.Value.Kind != RvalueKind.Use)
        {
            return false;
        }

        source = Code.Operands[only.Value.FirstOperand];
        return source.Kind == OperandKind.Integer
            || (source.Kind == OperandKind.Copy && source.Place.Count == 0 && LocalOf(source.Place.Root).Name >= 0);
    }

    // Why a loan is still active.
    private string Reason(int holder)
    {
        int name = LocalOf(holder).Name;
        if (name < 0)
        {
            return "lasts until the end of the call, assignment or loop that needs it";
        }

        string reference = Code.Strings[name];
        var program = _program.Peek();
        int use = Places.FindNextUse(in program, _method, holder, _block, _statement + 1);
        return use >= 0 ? $"is still needed, because '{reference}' is used at {Code.Position(use)}" : $"is still needed for '{reference}'";
    }
}
