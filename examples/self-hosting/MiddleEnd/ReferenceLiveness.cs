using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// What a statement or terminator does with the local references: the one that it binds, or -1, the second one that a split
// binds, and those that it uses.
// A reference that is moved is also used, but ends there.
internal sealed class ReferenceEffects
{
    public int Bound = -1;
    public int AlsoBound = -1;
    public List<int> Used = new();
    public List<int> Moved = new();

    public void Clear()
    {
        Bound = -1;
        AlsoBound = -1;
        Used.Clear();
        Moved.Clear();
    }
}

// Decides where local references end, and marks that: ReferenceLiveness.cs of the compiler, and ADR-0025.
internal sealed class ReferenceLiveness
{
    private readonly Stack<Mir> _program = new();
    private MethodInfo _method;

    // The local references of the method have the numbers from 0, in the order of the locals. -1 for all other locals.
    private readonly List<int> _slots = new();
    private readonly List<int> _references = new();

    // For a local that holds a place behind a local reference, that reference. The hold needs it until it ends.
    private readonly List<int> _held = new();

    // For every block and then every reference, whether it is live at the start.
    private bool[] _atEntry = new bool[0];
    private readonly ReferenceEffects _effects = new();
    private List<Place> _places = new();

    // The new blocks of the method. Their statements are numbers in the lists of the program.
    private readonly List<Block> _blocks = new();
    private readonly List<int> _edgesInto = new();

    // The references that end where a block starts, in the order in which they end.
    private readonly List<List<int>> _endsAtStart = new();

    private Mir Code => _program.Peek();

    public void Take(Mir program) => _program.Push(program);

    public Mir Give() => _program.Pop();

    // Requires a program without errors.
    public void Run()
    {
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            var method = Code.Methods[i];
            _method = method;
            FindReferences();
            if (_references.Count > 0)
            {
                Solve();
                Rewrite();
                method = _method;
                Code.Methods[i] = method;
            }
        }
    }

    private void FindReferences()
    {
        _slots.Clear();
        _references.Clear();
        _held.Clear();
        for (int i = 0; i < _method.LocalCount; i++)
        {
            var local = Code.Locals[_method.FirstLocal + i];
            bool isTracked = Code.IsReference(local.Type) && local.Kind is LocalKind.User or LocalKind.Temporary;
            _held.Add(-1);
            _slots.Add(isTracked ? _references.Count : -1);
            if (isTracked)
            {
                _references.Add(i);
            }
        }
    }

    private void FindEffects(Statement statement)
    {
        _effects.Clear();
        if (statement.Kind == StatementKind.StorageDead)
        {
            if (_held[statement.Local] >= 0)
            {
                _effects.Used.Add(_held[statement.Local]);
            }

            return;
        }

        var program = _program.Peek();
        Places.Of(in program, statement, ref _places);
        bool isBinding = statement.Kind == StatementKind.Assign && statement.Place.Count == 0 && _slots[statement.Place.Root] >= 0;
        if (isBinding)
        {
            _effects.Bound = _slots[statement.Place.Root];
        }

        if (statement.Kind == StatementKind.Split)
        {
            _effects.Bound = _slots[statement.Local];
            _effects.AlsoBound = _slots[statement.Value.Code];
        }

        AddUsed(isBinding ? _places.Count - 1 : _places.Count);
    }

    private void FindEffects(Block block)
    {
        _effects.Clear();
        var program = _program.Peek();
        Places.OfTerminator(in program, block, ref _places);
        bool isWhole = block.Kind == TerminatorKind.Call && block.HasDestination && block.Destination.Count == 0;
        if (isWhole)
        {
            _effects.Bound = _slots[block.Destination.Root];
        }

        AddUsed(isWhole ? _places.Count - 1 : _places.Count);
        for (int i = 0; i < block.OperandCount; i++)
        {
            var argument = Code.Operands[block.FirstOperand + i];
            if (argument.Kind == OperandKind.Move && _slots[argument.Place.Root] >= 0)
            {
                _effects.Moved.Add(_slots[argument.Place.Root]);
            }
        }
    }

    private void AddUsed(int count)
    {
        for (int i = 0; i < count; i++)
        {
            int slot = _slots[_places[i].Root];
            if (slot >= 0)
            {
                _effects.Used.Add(slot);
            }
        }
    }

    // Goes from after a statement to before it.
    private void Visit(ref bool[] live)
    {
        if (_effects.Bound >= 0)
        {
            live[_effects.Bound] = false;
        }

        if (_effects.AlsoBound >= 0)
        {
            live[_effects.AlsoBound] = false;
        }

        foreach (int slot in _effects.Used)
        {
            live[slot] = true;
        }

        foreach (int slot in _effects.Moved)
        {
            live[slot] = true;
        }
    }

    private void FindLiveAfter(Block block, ref bool[] live)
    {
        for (int slot = 0; slot < live.Length; slot++)
        {
            live[slot] = false;
            for (int i = 0; i < Mir.SuccessorCount(block); i++)
            {
                live[slot] |= _atEntry[Mir.Successor(block, i) * live.Length + slot];
            }
        }
    }

    // The sets only grow, so this ends.
    private void Solve()
    {
        int blocks = _method.BlockCount;
        int count = _references.Count;
        for (int i = 0; i < blocks; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; n < block.StatementCount; n++)
            {
                var statement = Code.Statements[block.FirstStatement + n];
                if (statement.Kind == StatementKind.Assign && statement.Value.Kind == RvalueKind.Hold && _slots[statement.Value.Place.Root] >= 0)
                {
                    _held[statement.Place.Root] = _slots[statement.Value.Place.Root];
                }
            }
        }

        _atEntry = new bool[blocks * count];
        var live = new bool[count];
        bool hasChanged = true;
        while (hasChanged)
        {
            hasChanged = false;
            for (int i = blocks - 1; i >= 0; i--)
            {
                var block = Code.Blocks[_method.FirstBlock + i];
                FindLiveAfter(block, ref live);
                FindEffects(block);
                Visit(ref live);
                for (int n = block.StatementCount - 1; n >= 0; n--)
                {
                    FindEffects(Code.Statements[block.FirstStatement + n]);
                    Visit(ref live);
                }

                for (int slot = 0; slot < count; slot++)
                {
                    if (live[slot] && !_atEntry[i * count + slot])
                    {
                        _atEntry[i * count + slot] = true;
                        hasChanged = true;
                    }
                }
            }
        }
    }

    // Puts the ends into the method.
    private void Rewrite()
    {
        int blocks = _method.BlockCount;
        _blocks.Clear();
        _edgesInto.Clear();
        _endsAtStart.Clear();
        for (int i = 0; i < blocks; i++)
        {
            _blocks.Add(new Block());
            _edgesInto.Add(i == 0 ? 1 : 0); // The call of the method.
            _endsAtStart.Add(new List<int>());
        }

        for (int i = 0; i < blocks; i++)
        {
            var block = Code.Blocks[_method.FirstBlock + i];
            for (int n = 0; n < Mir.SuccessorCount(block); n++)
            {
                _edgesInto[Mir.Successor(block, n)]++;
            }
        }

        var live = new bool[_references.Count];
        for (int i = 0; i < blocks; i++)
        {
            InsertEnds(i, ref live);
        }

        // Statements that end references where a block starts come before the others.
        int first = Code.Blocks.Count;
        for (int i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            if (i < blocks && _endsAtStart[i].Count > 0)
            {
                int start = Code.Statements.Count;
                for (int n = 0; n < _endsAtStart[i].Count; n++)
                {
                    int slot = _endsAtStart[i][n];
                    AddEnd(slot);
                }

                for (int n = 0; n < block.StatementCount; n++)
                {
                    var statement = Code.Statements[block.FirstStatement + n];
                    Code.Statements.Add(statement);
                }

                block.FirstStatement = start;
                block.StatementCount = Code.Statements.Count - start;
            }

            Code.Blocks.Add(block);
        }

        _method.FirstBlock = first;
        _method.BlockCount = _blocks.Count;
    }

    private void AddEnd(int slot)
    {
        var end = new Statement { Kind = StatementKind.StorageDead, Local = _references[slot], Span = -1 };
        Code.Statements.Add(end);
    }

    private void InsertEnds(int index, ref bool[] live)
    {
        var block = Code.Blocks[_method.FirstBlock + index];
        FindLiveAfter(block, ref live);
        FindEffects(block);
        Visit(ref live);

        // What is live at the end of the block, or bound by its call.
        var atEnd = new bool[live.Length];
        for (int slot = 0; slot < live.Length; slot++)
        {
            atEnd[slot] = live[slot];
        }

        foreach (int slot in _effects.Moved)
        {
            atEnd[slot] = false;
        }

        if (_effects.Bound >= 0)
        {
            atEnd[_effects.Bound] = true;
        }

        // Backwards: the number of a statement, or -1 - s for the end of the reference s. The references that were bound last
        // end first.
        var reversed = new List<int>();
        for (int i = block.StatementCount - 1; i >= 0; i--)
        {
            var statement = Code.Statements[block.FirstStatement + i];
            if (statement.Kind == StatementKind.StorageDead && _slots[statement.Local] >= 0)
            {
                continue; // The end of a scope does not matter.
            }

            FindEffects(statement);
            for (int slot = 0; slot < live.Length; slot++)
            {
                if (!live[slot] && (slot == _effects.Bound || slot == _effects.AlsoBound || _effects.Used.Contains(slot)))
                {
                    reversed.Add(-1 - slot);
                }
            }

            reversed.Add(block.FirstStatement + i);
            Visit(ref live);
        }

        block.FirstStatement = Code.Statements.Count;
        block.StatementCount = reversed.Count;
        for (int i = reversed.Count - 1; i >= 0; i--)
        {
            int item = reversed[i];
            if (item < 0)
            {
                AddEnd(-1 - item);
            }
            else
            {
                var statement = Code.Statements[item];
                Code.Statements.Add(statement);
            }
        }

        if (Mir.SuccessorCount(block) > 0)
        {
            block.Next = Redirect(block.Next, in atEnd);
        }

        if (Mir.SuccessorCount(block) > 1)
        {
            block.Otherwise = Redirect(block.Otherwise, in atEnd);
        }

        _blocks[index] = block;
    }

    // Ends the references that are not live in the successor. Where other edges lead there too, that needs a new block.
    private int Redirect(int successor, in bool[] atEnd)
    {
        var ended = new List<int>();
        for (int slot = atEnd.Length - 1; slot >= 0; slot--)
        {
            if (atEnd[slot] && !_atEntry[successor * atEnd.Length + slot])
            {
                ended.Add(slot);
            }
        }

        if (ended.Count == 0)
        {
            return successor;
        }

        if (_edgesInto[successor] == 1)
        {
            _endsAtStart[successor] = ended;
            return successor;
        }

        var added = new Block { FirstStatement = Code.Statements.Count, StatementCount = ended.Count, Kind = TerminatorKind.Goto, Next = successor, Span = -1 };
        foreach (int slot in ended)
        {
            AddEnd(slot);
        }

        _blocks.Add(added);
        return _blocks.Count - 1;
    }
}
