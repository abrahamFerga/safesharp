using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// Finds uses of owners that can be null: NullAnalysis.cs of the compiler, and ADR-0014. A loan excludes every other access to a
// place, so nothing that this analysis cannot see changes one.
internal sealed class NullAnalysis
{
    public List<Diagnostic> Diagnostics = new();
    private readonly Stack<Mir> _program = new();
    private MethodInfo _method;

    // Places of a type that can be null, but that have an object on every path to this point.
    private List<Place> _objects = new();
    private List<Place> _places = new();
    private bool _isReporting;

    // The local that gets a reference to the places of the current statement, or -1.
    private int _reference = -1;

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    // Requires a program in which the analyses of ownership and borrowing find no errors.
    public void Run()
    {
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            var method = Code.Methods[i];
            _method = method;
            if (UsesNullable())
            {
                RunMethod();
            }
        }
    }

    private bool UsesNullable()
    {
        var program = _program.Peek();
        for (int i = 0; i < _method.BlockCount; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; n < block.StatementCount; n++)
            {
                var statement = Code.Statements[block.FirstStatement + n];
                Places.Of(in program, statement, ref _places);
                if ((statement.Kind == StatementKind.Assign && statement.Value.Kind == RvalueKind.Unwrap) || HasNonNull())
                {
                    return true;
                }
            }

            Places.OfTerminator(in program, block, ref _places);
            if (HasNonNull())
            {
                return true;
            }
        }

        return false;
    }

    private bool HasNonNull()
    {
        foreach (var place in _places)
        {
            for (int i = 0; i < place.Count; i++)
            {
                if (Code.Projections[place.First + i].Kind == ProjectionKind.NonNull)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private int TypeOf(int local) => Code.Locals[_method.FirstLocal + local].Type;

    private void RunMethod()
    {
        _isReporting = false;
        var atEntry = new List<Place>?[_method.BlockCount];
        atEntry[0] = new List<Place>();
        Solve(ref atEntry);
        _isReporting = true;
        for (int i = 0; i < _method.BlockCount; i++)
        {
            Copy(in atEntry[i], ref _objects);
            var block = Code.Blocks[_method.FirstBlock + i];
            Visit(block);
        }
    }

    private static void Copy(in List<Place>? from, ref List<Place> to)
    {
        to.Clear();
        if (from != null)
        {
            foreach (var place in from)
            {
                to.Add(place);
            }
        }
    }

    // The sets only get smaller, so this ends.
    private void Solve(ref List<Place>?[] atEntry)
    {
        var pending = FindWork();
        while (pending.TryTake(out int index))
        {
            var block = Code.Blocks[_method.FirstBlock + index];
            Copy(in atEntry[index], ref _objects);
            Visit(block);
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                int before = _objects.Count;
                RememberTested(block, i);
                int next = Mir.Successor(block, i);
                if (Merge(ref atEntry[next]))
                {
                    pending.Add(next);
                }

                // The other successor does not know it.
                if (_objects.Count > before)
                {
                    _objects.RemoveAt(before);
                }
            }
        }
    }

    private WorkList FindWork()
    {
        var program = _program.Peek();
        return new WorkList(in program, _method);
    }

    // What the end of a block tests has an object if this successor follows.
    private void RememberTested(Block block, int successor)
    {
        var program = _program.Peek();
        if (Places.HasObject(in program, block, successor, out var tested))
        {
            Remember(tested);
        }
    }

    private bool Merge(ref List<Place>? target)
    {
        if (target == null)
        {
            var copy = new List<Place>();
            foreach (var place in _objects)
            {
                copy.Add(place);
            }

            target = copy;
            return true;
        }

        bool hasChanged = false;
        for (int i = target.Count - 1; i >= 0; i--)
        {
            if (!IsKnown(target[i]))
            {
                target.RemoveAt(i);
                hasChanged = true;
            }
        }

        return hasChanged;
    }

    private bool IsKnown(Place place)
    {
        foreach (var known in _objects)
        {
            if (Code.IsSamePlace(known, place))
            {
                return true;
            }
        }

        return false;
    }

    private void Remember(Place place)
    {
        if (!IsKnown(place))
        {
            _objects.Add(place);
        }
    }

    private void Forget(Place container)
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
        {
            if (Code.IsWithin(_objects[i], container))
            {
                _objects.RemoveAt(i);
            }
        }
    }

    // What was known about the parts of one place now holds for another one, which has a new value.
    private void MoveKnowledge(Place from, Place to, bool hasLost, Place lost)
    {
        var known = new List<Place>();
        for (int i = 0; i < _objects.Count; i++)
        {
            var place = _objects[i];
            if (Code.IsWithin(place, from))
            {
                known.Add(Code.Rebase(place, from.Count, to));
            }
        }

        if (hasLost)
        {
            Forget(lost);
        }

        Forget(to);
        foreach (var place in known)
        {
            Remember(place);
        }
    }

    // Like MoveKnowledge for an object that gets behind an interface: only whether there is one stays known, because the parts of an
    // object are only seen with its class.
    private void MoveObject(Place from, Place to, bool isLost)
    {
        bool isObject = IsKnown(from);
        if (isLost)
        {
            Forget(from);
        }

        Forget(to);
        if (isObject)
        {
            Remember(to);
        }
    }

    private void Visit(Block block)
    {
        for (int i = 0; i < block.StatementCount; i++)
        {
            var statement = Code.Statements[block.FirstStatement + i];
            Visit(statement);
        }

        var program = _program.Peek();
        Places.OfTerminator(in program, block, ref _places);
        UsePlaces(block.Kind == TerminatorKind.Call ? block.Span : -1);
        if (block.Kind != TerminatorKind.Call)
        {
            return;
        }

        ForgetMoved(block.FirstOperand, block.OperandCount);
        if (block.HasDestination)
        {
            Forget(block.Destination);
        }
    }

    private void ForgetMoved(int first, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = Code.Operands[first + i];
            if (operand.Kind == OperandKind.Move)
            {
                Forget(Mir.Whole(operand.Place.Root));
            }
        }
    }

    private void Visit(Statement statement)
    {
        var program = _program.Peek();
        Places.Of(in program, statement, ref _places);
        _reference = statement.Kind == StatementKind.Assign && statement.Value.Kind == RvalueKind.Borrow ? statement.Place.Root : -1;
        UsePlaces(statement.Span);
        _reference = -1;
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                VisitAssign(statement);
                break;

            case StatementKind.Replace:
                var value = Code.Operands[statement.Value.FirstOperand];
                if (value.Kind == OperandKind.Move)
                {
                    var source = Mir.Whole(value.Place.Root);
                    MoveKnowledge(source, statement.Place, true, source);
                }
                else
                {
                    Forget(statement.Place);
                }

                break;

            case StatementKind.Rebind:
                MoveKnowledge(statement.Place, Mir.Behind(statement.Local), true, Mir.Whole(statement.Local));
                break;

            case StatementKind.Split:
                Forget(statement.Place);
                Forget(Mir.Whole(statement.Local));
                Forget(Mir.Whole(statement.Value.Code));
                break;

            case StatementKind.StorageDead:
                Forget(Mir.Whole(statement.Local));
                break;
        }
    }

    private void VisitAssign(Statement assign)
    {
        var program = _program.Peek();
        int moved = Places.MovedLocal(in program, assign);
        var place = assign.Value.Place;
        if (assign.Value.Kind == RvalueKind.Upcast)
        {
            MoveObject(Mir.Whole(place.Root), assign.Place, true);
            return;
        }

        if (moved >= 0)
        {
            VisitMove(assign, Mir.Whole(moved));
            return;
        }

        switch (assign.Value.Kind)
        {
            case RvalueKind.Take:
                MoveKnowledge(place, assign.Place, true, place);
                break;

            case RvalueKind.Share:
                MoveKnowledge(place, assign.Place, false, place);
                break;

            case RvalueKind.Borrow:
                var referent = Mir.Behind(assign.Place.Root);
                if (assign.Value.Code >= 0)
                {
                    MoveObject(place, referent, assign.Value.Flag);
                }
                else
                {
                    MoveKnowledge(place, assign.Value.IsWidened ? Code.NonNull(referent) : referent, assign.Value.Flag, place);
                }

                if (assign.Value.IsWidened)
                {
                    Remember(referent);
                }

                break;

            case RvalueKind.BorrowRange:
                if (assign.Value.Flag)
                {
                    Forget(place); // Of its elements. That there is an array is known about the place of its owner.
                }

                Forget(assign.Place);
                break;

            default:
                if (assign.Value.Kind is RvalueKind.Use or RvalueKind.Construct)
                {
                    ForgetMoved(assign.Value.FirstOperand, assign.Value.OperandCount);
                }

                Forget(assign.Place);
                break;
        }
    }

    private void VisitMove(Statement assign, Place source)
    {
        bool isUnwrapped = assign.Value.Kind == RvalueKind.Unwrap;
        if (isUnwrapped && !assign.Value.Flag && !IsKnown(source))
        {
            Report(
                Code.IsText(TypeOf(source.Root))
                    ? IsElement(source.Root)
                        ? "this element can be null, but a string is needed here, and a comparison proves nothing about an element; compare a variable that has it, or give another string for null with '??'"
                        : "this value can be null, but a string is needed here; compare it with null before, or give another string for null with '??'"
                    : Code.IsSharedObject(TypeOf(source.Root)) && IsElement(source.Root)
                        ? "this element can be null, but an object is needed here, and a comparison proves nothing about an element; compare a variable that has it"
                    : "this value can be null, but an object is needed here; compare it with null before; '!' only works before a member or an index and in foreach",
                assign.Span);
        }

        bool isWrapped = assign.Value.Kind == RvalueKind.Wrap;
        var from = isUnwrapped ? Code.NonNull(source) : assign.Value.Kind == RvalueKind.Downcast ? Code.As(source, assign.Value.Code) : source;
        MoveKnowledge(from, isWrapped ? Code.NonNull(assign.Place) : assign.Place, true, source);
        if (isWrapped)
        {
            Remember(assign.Place);
        }
    }

    // Whether a temporary has a share of an element of an array.
    private bool IsElement(int text)
    {
        for (int i = 0; i < _method.BlockCount; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; n < block.StatementCount; n++)
            {
                var statement = Code.Statements[block.FirstStatement + n];
                var shared = statement.Value.Place;
                if (statement.Kind == StatementKind.Assign
                    && statement.Value.Kind == RvalueKind.Share
                    && statement.Place.Count == 0
                    && statement.Place.Root == text
                    && shared.Count > 0
                    && Code.Projections[shared.First + shared.Count - 1].Kind == ProjectionKind.Index)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Whether the reference is only for a call that keeps nothing of it. The source does not always say so, see ADR-0052.
    private bool IsScopedArgument()
    {
        for (int i = 0; i < _method.BlockCount && _reference >= 0; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; block.Kind == TerminatorKind.Call && n < block.OperandCount; n++)
            {
                var argument = Code.Operands[block.FirstOperand + n];
                if (argument.Kind == OperandKind.Move
                    && argument.Place.Root == _reference
                    && Code.Locals[Code.Methods[block.Callee].FirstLocal + n + 1].IsScoped)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Requires an object in every owner on the way to a place. After that there is one, because otherwise the program has ended.
    private void UsePlaces(int span)
    {
        for (int n = 0; n < _places.Count; n++)
        {
            var place = _places[n];
            for (int i = 0; i < place.Count; i++)
            {
                var projection = Code.Projections[place.First + i];
                var owner = place;
                owner.Count = i;
                if (projection.Kind != ProjectionKind.NonNull || IsKnown(owner))
                {
                    continue;
                }

                if (!projection.IsAsserted && !projection.IsTrusted)
                {
                    Report(Explain(owner, projection.IsReferenced), span);
                }

                Remember(owner);
            }
        }
    }

    // Why an owner needs an object here, and what helps. A comparison with null proves nothing about an element, because every
    // access evaluates its index again, see ADR-0026.
    private string Explain(Place owner, bool isReferenced)
    {
        var program = _program.Peek();
        string? name = Places.Describe(in program, _method, owner);
        bool isElement = false;
        for (int i = 0; i < owner.Count; i++)
        {
            isElement |= Code.Projections[owner.First + i].Kind == ProjectionKind.Index;
        }

        string what = name != null ? $"'{name}'" : isElement ? "this element" : "this value";
        if (isReferenced && IsScopedArgument())
        {
            string way = isElement ? "first let 'ref readonly var x = ref ...' refer to it, and compare 'x'" : name == null ? "put it into a variable and compare that" : "compare it";
            return $"{what} can be null here, and the method that borrows it does not check that, also not with '!'; {way} with null before the call";
        }

        if (isReferenced)
        {
            return $"{what} can be null here, and C# does not check for null when it takes a reference, also not with '!'; {(isElement || name == null ? "" : "compare it with null before, or ")}give the reference a type with '?'";
        }

        string where = "which only works before a member or an index and in foreach";
        string fail = $"let the program fail in that case with '{(name != null ? $"{name}!" : "!")}', {where}";
        if (isElement)
        {
            return $"{what} can be null here, and a comparison with null proves nothing about an element; {fail}";
        }

        // A value without a name is a new one each time, such as the result of a call.
        return $"{what} can be null here; {(name != null ? "compare it with null before, or " : "")}{fail}";
    }

    private void Report(string message, int span)
    {
        if (_isReporting)
        {
            Diagnostics.Add(new Diagnostic { Code = Codes.MayBeNull, Message = message, Method = _method.Id, Span = span });
        }
    }
}
