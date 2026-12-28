using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// What is known about one owner or string. The places in the source are numbers of spans, or -1.
internal struct OwnerState
{
    public int Local;

    // Owns an object, has a share of a string, or is a struct with these, on every path.
    public bool IsLive;

    // Not live, but live on some path into an earlier join.
    public bool IsPartial;

    // The first move in source order that can reach this point.
    public int MovedAt;

    // For a resource that is live on some path: the first assignment that can have stored it.
    public int OpenedAt;
}

// A part of an object or struct from which the owner or struct was moved, and which has not been assigned since.
internal struct MovedPart
{
    // The number of the place in the order in which the analysis has recorded them.
    public int Place;
    public string? Name;
    public int Type;
    public int MovedAt;
    public bool IsPartial;

    // The local that has the moved value now, if there is only one. Otherwise -1, also for a struct, which is never null.
    public int Holder;
}

internal sealed class MoveState
{
    // Sorted by local. Those about which nothing is known are absent.
    public List<OwnerState> Owners = new();
    public List<MovedPart> Parts = new();

    public MoveState Copy()
    {
        var copy = new MoveState();
        CopyTo(ref copy);
        return copy;
    }

    public void CopyTo(ref MoveState other)
    {
        other.Owners.Clear();
        foreach (var owner in Owners)
        {
            other.Owners.Add(owner);
        }

        other.Parts.Clear();
        foreach (var part in Parts)
        {
            other.Parts.Add(part);
        }
    }

    public OwnerState Of(int local)
    {
        foreach (var owner in Owners)
        {
            if (owner.Local == local)
            {
                return owner;
            }
        }

        return new OwnerState { Local = local, MovedAt = -1, OpenedAt = -1 };
    }

    public void Set(OwnerState state)
    {
        int at = Owners.Count;
        while (at > 0 && Owners[at - 1].Local >= state.Local)
        {
            at--;
        }

        if (at < Owners.Count && Owners[at].Local == state.Local)
        {
            Owners[at] = state;
        }
        else
        {
            Owners.Insert(at, state);
        }
    }

    public void Remove(int local)
    {
        for (int i = 0; i < Owners.Count; i++)
        {
            if (Owners[i].Local == local)
            {
                Owners.RemoveAt(i);
                return;
            }
        }
    }

    // The position in the list of the part with a place, or -1.
    public int FindPart(int place)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].Place == place)
            {
                return i;
            }
        }

        return -1;
    }

    // Adds what is known on another path into the same point. Returns whether anything has changed.
    public bool Join(in MoveState other, in Mir mir)
    {
        bool hasChanged = false;
        for (int i = 0; i < Owners.Count; i++)
        {
            var known = Owners[i];
            var joined = Join(known, other.Of(known.Local), in mir);
            if (joined.IsLive != known.IsLive || joined.IsPartial != known.IsPartial || joined.MovedAt != known.MovedAt || joined.OpenedAt != known.OpenedAt)
            {
                Owners[i] = joined;
                hasChanged = true;
            }
        }

        foreach (var owner in other.Owners)
        {
            if (!HasOwner(owner.Local))
            {
                Set(Join(Of(owner.Local), owner, in mir));
                hasChanged = true;
            }
        }

        return JoinParts(in other, in mir) || hasChanged;
    }

    private bool HasOwner(int local)
    {
        foreach (var owner in Owners)
        {
            if (owner.Local == local)
            {
                return true;
            }
        }

        return false;
    }

    private static OwnerState Join(OwnerState a, OwnerState b, in Mir mir)
    {
        if (a.IsLive && b.IsLive)
        {
            a.OpenedAt = mir.First(a.OpenedAt, b.OpenedAt);
            return a;
        }

        return new OwnerState
        {
            Local = a.Local,
            IsPartial = a.IsLive || b.IsLive || a.IsPartial || b.IsPartial,
            MovedAt = mir.First(a.MovedAt, b.MovedAt),
            OpenedAt = -1,
        };
    }

    private bool JoinParts(in MoveState other, in Mir mir)
    {
        bool hasChanged = false;
        for (int i = 0; i < Parts.Count; i++)
        {
            var known = Parts[i];
            var joined = known;
            int position = other.FindPart(known.Place);
            if (position < 0)
            {
                joined.IsPartial = true;
            }
            else
            {
                var incoming = other.Parts[position];
                if (mir.StartsBefore(incoming.MovedAt, known.MovedAt))
                {
                    joined = incoming;
                }

                joined.IsPartial = known.IsPartial || incoming.IsPartial;
                joined.Holder = known.Holder == incoming.Holder ? known.Holder : -1;
            }

            if (joined.MovedAt != known.MovedAt || joined.IsPartial != known.IsPartial || joined.Holder != known.Holder)
            {
                Parts[i] = joined;
                hasChanged = true;
            }
        }

        foreach (var part in other.Parts)
        {
            if (FindPart(part.Place) < 0)
            {
                var added = part;
                added.IsPartial = true;
                Parts.Add(added);
                hasChanged = true;
            }
        }

        return hasChanged;
    }
}

// Finds uses of moved owners, and makes every release explicit: OwnershipAnalysis.cs of the compiler, and ADR-0005 and
// ADR-0014.
internal sealed class OwnershipAnalysis
{
    public List<Diagnostic> Diagnostics = new();
    private readonly Stack<Mir> _program = new();
    private readonly List<MethodInfo> _methods = new();
    private MethodInfo _method;
    private MoveState _state = new();

    // Every place that was a moved part. The numbers in a state are positions in this list.
    private readonly List<Place> _recorded = new();

    // Several ways out of a method can miss the same value.
    private readonly HashSet<Span> _reportedMoves = new();
    private readonly HashSet<Span> _reportedOpen = new();

    // False while the states are not final. Nothing is reported or written then.
    private bool _isReporting;
    private readonly List<Statement> _output = new();
    private readonly List<Block> _blocks = new();

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    // Requires a program without errors in its structure, for which FindSharedValues has run. Its methods stay as they are.
    public void Run()
    {
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            var method = Code.Methods[i];
            _method = method;
            if (HasOwners())
            {
                RunMethod();
            }

            _methods.Add(_method);
        }
    }

    // Puts the methods with explicit releases into the program.
    public void StoreMethods(ref Mir program)
    {
        for (int i = 0; i < _methods.Count; i++)
        {
            program.Methods[i] = _methods[i];
        }
    }

    private bool HasOwners()
    {
        for (int i = 0; i < _method.LocalCount; i++)
        {
            if (Code.IsReleased(TypeOf(i)) || Code.IsLoan(TypeOf(i)))
            {
                return true;
            }
        }

        return false;
    }

    private int TypeOf(int local) => Code.Locals[_method.FirstLocal + local].Type;

    private LocalKind KindOf(int local) => Code.Locals[_method.FirstLocal + local].Kind;

    private string? NameOf(int local)
    {
        int name = Code.Locals[_method.FirstLocal + local].Name;
        return name < 0 ? null : Code.Strings[name];
    }

    private bool IsVariable(int local) => KindOf(local) is LocalKind.Parameter or LocalKind.User;

    private void RunMethod()
    {
        _recorded.Clear();
        _reportedMoves.Clear();
        _reportedOpen.Clear();
        _isReporting = false;
        var atEntry = new MoveState?[_method.BlockCount];
        var entry = new MoveState();
        for (int i = 1; i <= _method.ParameterCount; i++)
        {
            if (Code.IsReleased(TypeOf(i)))
            {
                entry.Owners.Add(new OwnerState { Local = i, IsLive = true, MovedAt = -1, OpenedAt = -1 });
            }
        }

        atEntry[0] = entry;
        Solve(ref atEntry);
        Rewrite(in atEntry);
    }

    // A join can only make an owner less live, more partial or moved earlier, and the same holds for parts. So this ends.
    private void Solve(ref MoveState?[] atEntry)
    {
        var program = _program.Peek();
        var pending = new WorkList(in program, _method);
        while (pending.TryTake(out int index))
        {
            var block = Code.Blocks[_method.FirstBlock + index];
            atEntry[index]!.CopyTo(ref _state);
            Visit(block);
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                int next = Mir.Successor(block, i);
                var incoming = _state.Copy();
                if (i == 0)
                {
                    Refine(block, ref incoming);
                }

                if (Merge(ref atEntry[next], in incoming))
                {
                    pending.Add(next);
                }
            }
        }
    }

    private bool Merge(ref MoveState? target, in MoveState incoming)
    {
        if (target == null)
        {
            target = incoming.Copy();
            return true;
        }

        var program = _program.Peek();
        return target.Join(in incoming, in program);
    }

    // If a moved value is null, then so is the place that it comes from, also in C#.
    private void Refine(Block block, ref MoveState atExit)
    {
        var program = _program.Peek();
        if (atExit.Parts.Count == 0 || !Places.ComparesWithNull(in program, block, out var tested) || tested.Count > 0)
        {
            return;
        }

        for (int i = atExit.Parts.Count - 1; i >= 0; i--)
        {
            if (atExit.Parts[i].Holder == tested.Root)
            {
                atExit.Parts.RemoveAt(i);
            }
        }
    }

    private void Rewrite(in MoveState?[] atEntry)
    {
        _isReporting = true;
        _blocks.Clear();
        for (int i = 0; i < _method.BlockCount; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            _blocks.Add(block);
        }

        for (int i = 0; i < _method.BlockCount; i++)
        {
            _output.Clear();
            var block = _blocks[i];
            atEntry[i]!.CopyTo(ref _state);
            Visit(block);
            if (block.Kind == TerminatorKind.Goto)
            {
                foreach (int local in FindDrops(in atEntry[block.Next]))
                {
                    AddDrop(local);
                }
            }
            else
            {
                if (Mir.SuccessorCount(block) > 0)
                {
                    block.Next = Redirect(block.Next, in atEntry[block.Next]);
                }

                if (Mir.SuccessorCount(block) > 1)
                {
                    block.Otherwise = Redirect(block.Otherwise, in atEntry[block.Otherwise]);
                }
            }

            block.FirstStatement = Code.Statements.Count;
            block.StatementCount = _output.Count;
            for (int n = 0; n < _output.Count; n++)
            {
                var statement = _output[n];
                Code.Statements.Add(statement);
            }

            _blocks[i] = block;
        }

        int first = Code.Blocks.Count;
        for (int i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            Code.Blocks.Add(block);
        }

        _method.FirstBlock = first;
        _method.BlockCount = _blocks.Count;
    }

    // An owner that is live here but not at the start of the successor was moved or never assigned on another path. It cannot
    // be used after the join, so its object is freed on this edge.
    private List<int> FindDrops(in MoveState? successor)
    {
        var drops = new List<int>();
        for (int i = _state.Owners.Count - 1; i >= 0; i--)
        {
            var owner = _state.Owners[i];
            if (owner.IsLive && Code.IsReleased(TypeOf(owner.Local)) && !successor!.Of(owner.Local).IsLive)
            {
                drops.Add(owner.Local);
            }
        }

        foreach (int local in drops)
        {
            RequireNoResource(local);
        }

        return drops;
    }

    private int Redirect(int next, in MoveState? successor)
    {
        var drops = FindDrops(in successor);
        if (drops.Count == 0)
        {
            return next;
        }

        var block = new Block { FirstStatement = Code.Statements.Count, StatementCount = drops.Count, Kind = TerminatorKind.Goto, Next = next, Span = -1 };
        foreach (int local in drops)
        {
            var drop = new Statement { Kind = StatementKind.Drop, Local = local, Span = -1 };
            Code.Statements.Add(drop);
        }

        _blocks.Add(block);
        return _blocks.Count - 1;
    }

    private void Write(Statement statement)
    {
        if (_isReporting)
        {
            _output.Add(statement);
        }
    }

    private void AddDrop(int local) => Write(new Statement { Kind = StatementKind.Drop, Local = local, Span = -1 });

    private void Visit(Block block)
    {
        for (int i = 0; i < block.StatementCount; i++)
        {
            var statement = Code.Statements[block.FirstStatement + i];
            Visit(statement);
        }

        for (int i = 0; i < block.OperandCount; i++)
        {
            var operand = Code.Operands[block.FirstOperand + i];
            VisitOperand(operand, block.Kind == TerminatorKind.Call ? block.Span : -1);
        }

        if (block.Kind == TerminatorKind.Call && block.HasDestination)
        {
            Assign(block.Destination, block.Span);
        }
        else if (block.Kind == TerminatorKind.Return && Code.IsReleased(_method.ReturnType))
        {
            Move(0, -1);
        }
    }

    private void Visit(Statement statement)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                VisitAssign(statement);
                Write(statement);
                break;

            case StatementKind.Replace:
                var value = Code.Operands[statement.Value.FirstOperand];
                VisitOperand(value, statement.Span);
                Assign(statement.Place, statement.Span);
                int stored = value.Kind == OperandKind.Move ? TypeOf(value.Place.Root) : value.Kind == OperandKind.Null ? value.Type : -1;
                if (_isReporting && stored >= 0 && Code.IsResource(stored))
                {
                    ReportOpen(statement.Span, "is stored where another one can be, which the program would no longer close; return it instead");
                }

                Write(statement);
                break;

            case StatementKind.Check:
                CheckUse(statement.Place, statement.Span);
                Write(statement);
                break;

            case StatementKind.Rebind:
                CheckWholeUse(statement.Place, statement.Span);
                EndReference(statement.Local);
                Write(statement);
                break;

            case StatementKind.Split:
                VisitOperands(statement.Value.FirstOperand, 1, statement.Span);
                CheckWholeUse(statement.Place, statement.Span);
                Write(statement);
                break;

            case StatementKind.StorageDead:
                if (Code.IsLoan(TypeOf(statement.Local)))
                {
                    EndReference(statement.Local);
                    Write(statement);
                }
                else
                {
                    End(statement.Local);
                }

                break;

            case StatementKind.Close:
                Close(statement.Local, statement.Span);
                Write(statement);
                break;

            default:
                Write(statement); // Reads a value that always exists, and moves nothing.
                break;
        }
    }

    private void Close(int owner, int span)
    {
        var state = _state.Of(owner);
        if (_isReporting && !state.IsLive && state.MovedAt >= 0)
        {
            ReportGivenAway(owner, state.MovedAt);
        }
        else
        {
            Move(owner, span);
        }
    }

    // Whether 'using' closes a variable that it declares there. The call of a 'Dispose' of the program comes before that and has the same
    // place.
    private bool IsClosedAt(int owner, int span)
    {
        if (span < 0)
        {
            return false;
        }

        for (int i = 0; i < _method.BlockCount; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; n < block.StatementCount; n++)
            {
                var statement = Code.Statements[block.FirstStatement + n];
                if (statement.Kind == StatementKind.Close && statement.Local == owner && statement.Span >= 0 && Code.IsSameSpan(statement.Span, span))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void ReportGivenAway(int owner, int movedAt)
    {
        if (IsNewMove(movedAt))
        {
            string name = NameOf(owner) ?? $"_{owner}";
            Report(
                Codes.UseAfterMove,
                $"'{name}' gives its object away, but 'using' closes it at the end of the block; declare the variable without 'using' to give it away",
                movedAt);
        }
    }

    // The scope of a local ends.
    private void End(int local)
    {
        if (_state.Of(local).IsLive)
        {
            RequireNoResource(local);
            AddDrop(local);
        }

        _state.Remove(local);
        ForgetParts(Mir.Whole(local));
        ForgetHolder(local);
    }

    private bool IsNewMove(int span)
    {
        var at = Code.Spans[span];
        return _reportedMoves.Add(at);
    }

    private void VisitAssign(Statement assign)
    {
        // A value that only moves to another local still says whether its original place is null in C#.
        var held = new List<int>();
        var program = _program.Peek();
        int moved = Places.MovedLocal(in program, assign);
        if (moved >= 0)
        {
            foreach (var part in _state.Parts)
            {
                if (part.Holder == moved)
                {
                    held.Add(part.Place);
                }
            }
        }

        VisitValue(assign.Value, assign.Span);
        Assign(assign.Place, assign.Span);
        foreach (int place in held)
        {
            int position = _state.FindPart(place);
            if (position >= 0)
            {
                var part = _state.Parts[position];
                part.Holder = assign.Place.Root;
                _state.Parts[position] = part;
            }
        }

        if (assign.Value.Kind == RvalueKind.Take && assign.Span >= 0)
        {
            string name = NameOfPart(assign.Value.Place);
            ForgetParts(assign.Value.Place);
            _state.Parts.Add(new MovedPart
            {
                Place = Record(assign.Value.Place),
                Name = name,
                Type = TypeOf(assign.Place.Root),
                MovedAt = assign.Span,
                Holder = Code.IsNullable(TypeOf(assign.Place.Root)) ? assign.Place.Root : -1,
            });
        }
    }

    private string NameOfPart(Place place)
    {
        var program = _program.Peek();
        string? described = Places.Describe(in program, _method, place);
        return described != null ? $"'{described}'" : Unnamed(place);
    }

    // How messages name a place that C# has no name for: behind what a call lends or returns, or in a new object.
    private string Unnamed(Place place)
    {
        int root = TypeOf(place.Root);
        if (!Code.IsReference(root))
        {
            return $"a part of a new {(Code.IsOwner(root) ? "object" : "struct")}";
        }

        string kind = Code.IsOwner(Code.ElementOf(root)) ? "object" : "struct";
        string whole = Code.Types[root].IsLent ? "a lent object" : $"the {kind} that the call returns by reference";
        for (int i = 0; i < place.Count; i++)
        {
            if (Code.Projections[place.First + i].Kind is ProjectionKind.Field or ProjectionKind.Index)
            {
                return $"a part of {whole}";
            }
        }

        return whole;
    }

    private int Record(Place place)
    {
        for (int i = 0; i < _recorded.Count; i++)
        {
            if (Code.IsSamePlace(_recorded[i], place))
            {
                return i;
            }
        }

        _recorded.Add(place);
        return _recorded.Count - 1;
    }

    private void VisitValue(Rvalue value, int span)
    {
        for (int i = 0; i < value.PieceCount; i++)
        {
            var piece = Code.Pieces[value.FirstPiece + i];
            if (piece.Kind != PieceKind.Value)
            {
                CheckUse(piece.Characters, span);
            }

            VisitOperands(piece.FirstOperand, piece.OperandCount, span);
        }

        VisitOperands(value.FirstOperand, value.OperandCount, span);
        if (value.Kind is RvalueKind.Borrow or RvalueKind.BorrowRange or RvalueKind.Take)
        {
            CheckWholeUse(value.Place, span);
            if (value.Kind == RvalueKind.Borrow && value.Flag && value.Place.Count == 0)
            {
                ForgetHolder(value.Place.Root); // Something else can be stored in it.
            }
        }
        else if (Places.HasPlace(value.Kind))
        {
            CheckUse(value.Place, span);
        }
        else if (value.Kind is RvalueKind.Wrap or RvalueKind.Unwrap or RvalueKind.Upcast or RvalueKind.Downcast)
        {
            Move(value.Place.Root, span);
        }
    }

    private void VisitOperands(int first, int count, int span)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = Code.Operands[first + i];
            VisitOperand(operand, span);
        }
    }

    private void VisitOperand(Operand operand, int span)
    {
        if (operand.Kind == OperandKind.Copy)
        {
            CheckUse(operand.Place, span);
        }
        else if (operand.Kind == OperandKind.Move)
        {
            int source = operand.Place.Root;
            if (Code.IsReleased(TypeOf(source)))
            {
                Move(source, span);
            }
            else
            {
                CheckWholeUse(Mir.Behind(source), span);
                ForgetParts(Mir.Whole(source));
            }
        }
    }

    private void Move(int source, int span)
    {
        CheckWholeUse(Mir.Whole(source), span);
        ForgetHolder(source);
        ForgetParts(Mir.Whole(source));

        // Only variables can be named again. Forgetting temporaries keeps the state small.
        if (IsVariable(source))
        {
            _state.Set(new OwnerState { Local = source, MovedAt = span, OpenedAt = -1 });
        }
        else
        {
            _state.Remove(source);
        }
    }

    private void Assign(Place destination, int span)
    {
        int root = destination.Root;
        ForgetParts(destination);
        if (destination.Count > 0)
        {
            CheckUse(destination, span);
        }
        else if (Code.IsReleased(TypeOf(root)))
        {
            // The value was already evaluated, so nothing needs the previous object any more.
            if (_state.Of(root).IsLive)
            {
                RequireNoResource(root);
                AddDrop(root);
            }

            int opened = Code.IsResource(TypeOf(root)) ? span : -1;
            _state.Set(new OwnerState { Local = root, IsLive = true, MovedAt = -1, OpenedAt = opened });
            ForgetHolder(root);
        }
    }

    // Where this analysis would free the object of a local. It never does so with a resource, see ADR-0036.
    private void RequireNoResource(int owner)
    {
        if (_isReporting && Code.IsResource(TypeOf(owner)))
        {
            ReportOpen(_state.Of(owner).OpenedAt, "is not closed on every path; declare a variable for it with 'using var', or return it");
        }
    }

    private void ReportOpen(int opened, string problem)
    {
        if (opened >= 0)
        {
            var at = Code.Spans[opened];
            if (!_reportedOpen.Add(at))
            {
                return;
            }
        }

        Report(Codes.OpenResource, $"the resource {problem}", opened);
    }

    private void ForgetParts(Place container)
    {
        for (int i = _state.Parts.Count - 1; i >= 0; i--)
        {
            if (Code.IsWithin(_recorded[_state.Parts[i].Place], container))
            {
                _state.Parts.RemoveAt(i);
            }
        }
    }

    // The local no longer has the value that it got from some part.
    private void ForgetHolder(int local)
    {
        for (int i = 0; i < _state.Parts.Count; i++)
        {
            var part = _state.Parts[i];
            if (part.Holder == local)
            {
                part.Holder = -1;
                _state.Parts[i] = part;
            }
        }
    }

    // The moved parts of a local, in source order.
    private List<MovedPart> PartsOf(int local)
    {
        var parts = new List<MovedPart>();
        foreach (var part in _state.Parts)
        {
            if (_recorded[part.Place].Root != local)
            {
                continue;
            }

            int at = parts.Count;
            while (at > 0 && IsAfter(parts[at - 1], part))
            {
                at--;
            }

            parts.Insert(at, part);
        }

        return parts;
    }

    private bool IsAfter(MovedPart a, MovedPart b) =>
        Code.StartsBefore(b.MovedAt, a.MovedAt) || (!Code.StartsBefore(a.MovedAt, b.MovedAt) && a.Place > b.Place);

    // Nothing refers to the place through this reference any more. Whoever can use it next must find what C# has there.
    private void EndReference(int reference)
    {
        if (_isReporting)
        {
            foreach (var part in PartsOf(reference))
            {
                if (IsNewMove(part.MovedAt))
                {
                    Report(
                        Codes.MoveOutOfBorrow,
                        $"{part.Name} is moved here, so it must be assigned again {EndOf(reference)}",
                        part.MovedAt);
                }
            }
        }

        ForgetParts(Mir.Whole(reference));
    }

    private string EndOf(int reference)
    {
        if (KindOf(reference) == LocalKind.Parameter)
        {
            return "before the method returns, on every path";
        }

        string? name = NameOf(reference);
        if (name != null)
        {
            return $"while '{name}' refers to it, on every path";
        }

        return Code.Types[TypeOf(reference)].IsLent
            ? "through the same lent object, on every path; store that object in a variable first"
            : "while the reference that the call returned refers to it, on every path";
    }

    // For uses that can see every part of the place, such as moving or borrowing it.
    private void CheckWholeUse(Place place, int span)
    {
        CheckUse(place, span);
        if (!_isReporting || _state.Parts.Count == 0)
        {
            return;
        }

        foreach (var part in PartsOf(place.Root))
        {
            var moved = _recorded[part.Place];
            if (moved.Count > place.Count && Code.IsWithin(moved, place))
            {
                var program = _program.Peek();
                string whole = Code.KindOf(Places.TypeOf(in program, _method, place)) == TypeKind.Struct ? "struct" : "object";
                Report(
                    part.IsPartial ? Codes.MaybeMoved : Codes.UseAfterMove,
                    $"the {whole} {(part.IsPartial ? "can be" : "is")} incomplete here; {part.Name} was moved at {Code.Position(part.MovedAt)} and must be assigned again before",
                    span);
                return;
            }
        }
    }

    private void CheckUse(Place place, int span)
    {
        if (!_isReporting)
        {
            return;
        }

        int owner = place.Root;
        if (_state.Parts.Count > 0)
        {
            foreach (var part in PartsOf(owner))
            {
                if (Code.IsWithin(place, _recorded[part.Place]))
                {
                    ReportMoved(part.Name ?? "", part.Type, part.MovedAt, part.IsPartial, span);
                }
            }
        }

        if (!Code.IsReleased(TypeOf(owner)))
        {
            return;
        }

        var state = _state.Of(owner);
        if (state.IsLive)
        {
            return;
        }

        string name = NameOf(owner) ?? $"_{owner}";
        int at = IsVariable(owner) ? span : -1;
        if (state.MovedAt < 0)
        {
            // The official compiler reports this for locals, but only warns about fields.
            Report(
                Codes.UnassignedField,
                $"the field '{name}' has not been assigned {(state.IsPartial ? "on every path" : "yet")}",
                at);
            return;
        }

        if (IsClosedAt(owner, span))
        {
            ReportGivenAway(owner, state.MovedAt);
            return;
        }

        ReportMoved($"'{name}'", TypeOf(owner), state.MovedAt, state.IsPartial, at);
    }

    private void ReportMoved(string name, int type, int movedAt, bool isPartial, int span)
    {
        int owner = Code.IsNullable(type) ? Code.ElementOf(type) : type;
        int parameter = Code.KindOf(owner) == TypeKind.Owner ? Code.Classes[Code.Types[owner].Class].TypeParameter : -1;
        string move = $"moved at {Code.Position(movedAt)}";
        if (parameter >= 0)
        {
            string text = Code.Strings[parameter];
            move += $"; '{text}' can stand for a class, so its values are moved; to copy them, declare 'where {text} : unmanaged'";
        }

        bool isStruct = Code.IsMovedStruct(type);
        if (isStruct)
        {
            move += "; a value with an object or array is moved, not copied";
        }

        if (isPartial)
        {
            Report(Codes.MaybeMoved, $"{name} may not {(isStruct ? "have a value" : "own an object")} here; it can be {move}", span);
        }
        else
        {
            Report(Codes.UseAfterMove, $"{name} no longer {(isStruct ? "has a value" : "owns an object")}; it was {move}", span);
        }
    }

    private void Report(string code, string message, int span) =>
        Diagnostics.Add(new Diagnostic { Code = code, Message = message, Method = _method.Id, Span = span });
}
