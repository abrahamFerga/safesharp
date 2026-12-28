using System;
using System.Collections.Generic;

namespace SelfHosting;

// A trial of ADR-0004: src/SafeSharp.Analysis/ReferenceLiveness.cs, a part of the compiler, written in SafeSharp. It
// reads methods as tables of numbers and writes where each reference ends. ReferenceLivenessPortTests creates the tables
// and compares the results with those of the original.
//
// The input, with local variables and blocks numbered from 0:
//   program:    methods method*
//   method:     locals local* blocks block*
//   local:      isReference kind                                       kind: see LocalKind
//   block:      statements statement* terminator
//   statement:  0 root isWholeLocal isHold uses use*                   an assignment to root or a part of it
//               1 local                                                the end of the scope of a local
//               2 uses use*                                            anything else
//               3 root second uses use*                                a split of a span, which binds two references
//   terminator: 0 block                                                goto
//               1 block block uses use*                                a branch
//               2 block 0 uses use* moves move*                        a call without a result
//               2 block 1 root isWholeLocal uses use* moves move*      a call that stores its result
//               3                                                      a return
//               4                                                      a failure
// A use is the local at the start of a place that is read or written, and a move a local that is passed as a whole.
//
// The output, for every method: the number of blocks, and a line for each. "~2" ends reference 2, "0" is the first
// statement that the block had, and the numbers after ">" are the blocks that follow.
internal static class Program
{
    private const int MaxMethods = 1_000_000;

    private static int Main()
    {
        var input = new Input();
        int methods = input.Read(MaxMethods);
        for (int i = 0; i < methods; i++)
        {
            var method = Method.Read(ref input);
            if (input.HasFailed)
            {
                break;
            }

            var analysis = new MethodAnalysis(method);
            analysis.Run();
            analysis.Print();
        }

        if (!input.IsAtEnd())
        {
            Console.WriteLine("malformed input");
            return 2;
        }

        return 0;
    }
}

internal enum LocalKind
{
    Return,
    Parameter,
    User,
    Temporary,
}

internal struct Local
{
    public bool IsReference;
    public LocalKind Kind;
}

internal enum StatementKind
{
    Assign,
    StorageDead,
    Other,
    Split,
}

// The uses are in Method.Uses.
internal struct Statement
{
    public StatementKind Kind;
    public int Root;
    public int Second;
    public bool IsWholeLocal;
    public bool IsHold;
    public int FirstUse;
    public int UseCount;
}

internal enum TerminatorKind
{
    Goto,
    CondBranch,
    Call,
    Return,
    Fail,
}

// A block and its terminator. The statements, uses and moves are in the lists of the method.
internal struct Block
{
    public int FirstStatement;
    public int StatementCount;
    public TerminatorKind Kind;
    public int SuccessorCount;
    public int Successor;
    public int SecondSuccessor;
    public bool HasDestination;
    public int Root;
    public bool IsWholeLocal;
    public int FirstUse;
    public int UseCount;
    public int FirstMove;
    public int MoveCount;
}

internal sealed class Method
{
    private const int MaxCount = 1_000_000;

    public readonly List<Local> Locals = new();
    public readonly List<Block> Blocks = new();
    public readonly List<Statement> Statements = new();
    public List<int> Uses = new();
    public List<int> Moves = new();

    // The result has a meaning only if the input has not failed.
    public static Method Read(ref Input input)
    {
        var method = new Method();
        int locals = input.Read(MaxCount);
        for (int i = 0; i < locals; i++)
        {
            bool isReference = input.ReadBool();
            method.Locals.Add(new Local { IsReference = isReference, Kind = (LocalKind)input.Read(4) });
        }

        int blocks = input.Read(MaxCount);
        if (blocks == 0)
        {
            input.Fail(); // Every method has an entry block.
        }

        for (int i = 0; i < blocks; i++)
        {
            int first = method.Statements.Count;
            int statements = input.Read(MaxCount);
            for (int n = 0; n < statements; n++)
            {
                method.ReadStatement(ref input);
            }

            method.ReadTerminator(ref input, first, blocks);
        }

        return method;
    }

    private void ReadStatement(ref Input input)
    {
        var statement = new Statement { Kind = (StatementKind)input.Read(4), FirstUse = Uses.Count };
        if (statement.Kind != StatementKind.Other)
        {
            statement.Root = input.Read(Locals.Count);
        }

        if (statement.Kind == StatementKind.Split)
        {
            statement.Second = input.Read(Locals.Count);
        }

        if (statement.Kind == StatementKind.Assign)
        {
            statement.IsWholeLocal = input.ReadBool();
            statement.IsHold = input.ReadBool();
        }

        if (statement.Kind != StatementKind.StorageDead)
        {
            statement.UseCount = ReadLocals(ref input, ref Uses, Locals.Count);
        }

        if (statement.IsHold && statement.UseCount != 1)
        {
            input.Fail(); // A hold keeps one place.
        }

        Statements.Add(statement);
    }

    private void ReadTerminator(ref Input input, int firstStatement, int blocks)
    {
        var block = new Block
        {
            FirstStatement = firstStatement,
            StatementCount = Statements.Count - firstStatement,
            Kind = (TerminatorKind)input.Read(5),
            FirstUse = Uses.Count,
            FirstMove = Moves.Count,
        };

        switch (block.Kind)
        {
            case TerminatorKind.Goto:
                block.SuccessorCount = 1;
                block.Successor = input.Read(blocks);
                break;
            case TerminatorKind.CondBranch:
                block.SuccessorCount = 2;
                block.Successor = input.Read(blocks);
                block.SecondSuccessor = input.Read(blocks);
                block.UseCount = ReadLocals(ref input, ref Uses, Locals.Count);
                break;
            case TerminatorKind.Call:
                block.SuccessorCount = 1;
                block.Successor = input.Read(blocks);
                block.HasDestination = input.ReadBool();
                if (block.HasDestination)
                {
                    block.Root = input.Read(Locals.Count);
                    block.IsWholeLocal = input.ReadBool();
                }

                block.UseCount = ReadLocals(ref input, ref Uses, Locals.Count);
                block.MoveCount = ReadLocals(ref input, ref Moves, Locals.Count);
                break;
        }

        Blocks.Add(block);
    }

    private static int ReadLocals(ref Input input, ref List<int> destination, int locals)
    {
        int count = input.Read(MaxCount);
        for (int i = 0; i < count; i++)
        {
            destination.Add(input.Read(locals));
        }

        return count;
    }
}

// What a statement or terminator does with references.
internal sealed class Effects
{
    // The reference that it binds, or -1, and the second one of a split.
    public int Bound = -1;
    public int AlsoBound = -1;
    public readonly List<int> Used = new();
    public readonly List<int> Moved = new();
}

// A set of locals of one method. SafeSharp has no arrays of library objects, so HashSet<int>[] is not possible.
internal sealed class LocalSet
{
    private readonly bool[] _contains;

    public LocalSet(int locals)
    {
        _contains = new bool[locals];
    }

    public int Count { get; private set; }

    public bool Contains(int local) => _contains[local];

    public void Add(int local)
    {
        if (!_contains[local])
        {
            _contains[local] = true;
            Count++;
        }
    }

    public void Remove(int local)
    {
        if (_contains[local])
        {
            _contains[local] = false;
            Count--;
        }
    }

    public void AddTo(ref LocalSet other)
    {
        for (int i = 0; i < _contains.Length; i++)
        {
            if (_contains[i])
            {
                other.Add(i);
            }
        }
    }

    // The references that were bound last end first.
    public void PrintEnds()
    {
        for (int i = _contains.Length - 1; i >= 0; i--)
        {
            if (_contains[i])
            {
                Console.Write($"~{i} ");
            }
        }
    }
}

// The statements of a block of the result: the number of a statement of the original block, or -1 - r for the end of r.
internal sealed class NewBlock
{
    public readonly List<int> Items = new();
    public int SuccessorCount;
    public int Successor;
    public int SecondSuccessor;

    public void Print()
    {
        foreach (int item in Items)
        {
            if (item < 0)
            {
                Console.Write($"~{-1 - item} ");
            }
            else
            {
                Console.Write($"{item} ");
            }
        }

        Console.Write('>');
        if (SuccessorCount > 0)
        {
            Console.Write($" {Successor}");
        }

        if (SuccessorCount > 1)
        {
            Console.Write($" {SecondSuccessor}");
        }

        Console.WriteLine();
    }
}

// An edge of the control flow graph, in a list of the edges with the same target.
internal struct Edge
{
    public int Source;
    public int Next;
}

internal sealed class MethodAnalysis
{
    private readonly Method _method;
    private readonly int _locals;

    // For every hold of a place behind a local reference, that reference, or -1. The hold needs it until it ends.
    private readonly int[] _held;

    // The references that are live at the start of every block.
    private readonly LocalSet?[] _atEntry;

    // Where only one edge leads into a block, references that end on the edge can end in the block.
    private readonly int[] _edgesInto;
    private readonly LocalSet?[] _atStart;

    // Every edge can add a block, and a block has two edges at most.
    private readonly NewBlock?[] _blocks;
    private int _blockCount;

    public MethodAnalysis(Method method)
    {
        int locals = method.Locals.Count;
        int blocks = method.Blocks.Count;
        _method = method;
        _locals = locals;
        _held = new int[locals];
        _atEntry = new LocalSet?[blocks];
        _edgesInto = new int[blocks];
        _atStart = new LocalSet?[blocks];
        _blocks = new NewBlock?[3 * blocks];
        _blockCount = blocks;

        for (int i = 0; i < locals; i++)
        {
            _held[i] = -1;
        }

        for (int i = 0; i < blocks; i++)
        {
            _atEntry[i] = new LocalSet(locals);
        }
    }

    public void Run()
    {
        FindHolds();
        Solve();
        _edgesInto[0] = 1; // The call of the method.
        foreach (var block in _method.Blocks)
        {
            if (block.SuccessorCount > 0)
            {
                _edgesInto[block.Successor]++;
            }

            if (block.SuccessorCount > 1)
            {
                _edgesInto[block.SecondSuccessor]++;
            }
        }

        for (int i = 0; i < _method.Blocks.Count; i++)
        {
            var block = InsertEnds(i);
            _blocks[i] = block;
        }
    }

    public void Print()
    {
        Console.WriteLine(_blockCount);
        for (int i = 0; i < _blockCount; i++)
        {
            if (i < _atStart.Length)
            {
                var ended = _atStart[i];
                if (ended != null)
                {
                    ended.PrintEnds();
                }
            }

            _blocks[i]!.Print();
        }
    }

    private bool IsTracked(int local)
    {
        var tested = _method.Locals[local];
        return tested.IsReference && (tested.Kind == LocalKind.User || tested.Kind == LocalKind.Temporary);
    }

    // Not in the constructor as in the original, because SafeSharp cannot call IsTracked there.
    private void FindHolds()
    {
        foreach (var statement in _method.Statements)
        {
            if (statement.IsHold && IsTracked(_method.Uses[statement.FirstUse]))
            {
                _held[statement.Root] = _method.Uses[statement.FirstUse];
            }
        }
    }

    // The sets only grow, so the iteration ends.
    private void Solve()
    {
        int count = _method.Blocks.Count;
        var firstEdge = new int[count];
        for (int i = 0; i < count; i++)
        {
            firstEdge[i] = -1;
        }

        var edges = new List<Edge>();
        var pending = new Stack<int>();
        var isPending = new bool[count];
        for (int i = 0; i < count; i++)
        {
            pending.Push(i); // The last block is the first to be visited.
            isPending[i] = true;
            var block = _method.Blocks[i];
            if (block.SuccessorCount > 0)
            {
                edges.Add(new Edge { Source = i, Next = firstEdge[block.Successor] });
                firstEdge[block.Successor] = edges.Count - 1;
            }

            if (block.SuccessorCount > 1)
            {
                edges.Add(new Edge { Source = i, Next = firstEdge[block.SecondSuccessor] });
                firstEdge[block.SecondSuccessor] = edges.Count - 1;
            }
        }

        while (pending.TryPop(out int index))
        {
            isPending[index] = false;
            var block = _method.Blocks[index];
            var live = LiveAfter(block);
            var atEnd = EffectsOfTerminator(block);
            Visit(ref live, in atEnd);
            for (int i = block.StatementCount - 1; i >= 0; i--)
            {
                var effects = EffectsOfStatement(_method.Statements[block.FirstStatement + i]);
                Visit(ref live, in effects);
            }

            if (live.Count > _atEntry[index]!.Count)
            {
                _atEntry[index] = live;
                for (int e = firstEdge[index]; e >= 0; e = edges[e].Next)
                {
                    int predecessor = edges[e].Source;
                    if (!isPending[predecessor])
                    {
                        isPending[predecessor] = true;
                        pending.Push(predecessor);
                    }
                }
            }
        }
    }

    // Moves a set of live references from the point after a statement to the one before it.
    private static void Visit(ref LocalSet live, in Effects effects)
    {
        if (effects.Bound >= 0)
        {
            live.Remove(effects.Bound);
        }

        if (effects.AlsoBound >= 0)
        {
            live.Remove(effects.AlsoBound);
        }

        foreach (int used in effects.Used)
        {
            live.Add(used);
        }

        foreach (int moved in effects.Moved)
        {
            live.Add(moved);
        }
    }

    private LocalSet LiveAfter(Block block)
    {
        var live = new LocalSet(_locals);
        if (block.SuccessorCount > 0)
        {
            _atEntry[block.Successor]!.AddTo(ref live);
        }

        if (block.SuccessorCount > 1)
        {
            _atEntry[block.SecondSuccessor]!.AddTo(ref live);
        }

        return live;
    }

    private NewBlock InsertEnds(int index)
    {
        var block = _method.Blocks[index];
        var live = LiveAfter(block);
        var last = EffectsOfTerminator(block);
        Visit(ref live, in last);

        var atEnd = new LocalSet(_locals);
        live.AddTo(ref atEnd);
        foreach (int moved in last.Moved)
        {
            atEnd.Remove(moved);
        }

        if (last.Bound >= 0)
        {
            atEnd.Add(last.Bound);
        }

        // From the last statement to the first.
        var result = new NewBlock();
        for (int i = block.StatementCount - 1; i >= 0; i--)
        {
            var statement = _method.Statements[block.FirstStatement + i];
            if (statement.Kind == StatementKind.StorageDead && IsTracked(statement.Root))
            {
                continue; // The end of a scope does not matter.
            }

            var effects = EffectsOfStatement(statement);
            var ended = new LocalSet(_locals);
            foreach (int used in effects.Used)
            {
                if (!live.Contains(used))
                {
                    ended.Add(used);
                }
            }

            if (effects.Bound >= 0 && !live.Contains(effects.Bound))
            {
                ended.Add(effects.Bound);
            }

            if (effects.AlsoBound >= 0 && !live.Contains(effects.AlsoBound))
            {
                ended.Add(effects.AlsoBound);
            }

            for (int local = 0; local < _locals; local++)
            {
                if (ended.Contains(local))
                {
                    result.Items.Add(-1 - local);
                }
            }

            result.Items.Add(i);
            Visit(ref live, in effects);
        }

        result.Items.Reverse();
        result.SuccessorCount = block.SuccessorCount;
        if (block.SuccessorCount > 0)
        {
            result.Successor = Redirect(block.Successor, in atEnd);
        }

        if (block.SuccessorCount > 1)
        {
            result.SecondSuccessor = Redirect(block.SecondSuccessor, in atEnd);
        }

        return result;
    }

    // Ends the references that are not live in the successor, in it or in a new block on the way to it.
    private int Redirect(int successor, in LocalSet atEnd)
    {
        var ended = new LocalSet(_locals);
        for (int local = 0; local < _locals; local++)
        {
            if (atEnd.Contains(local) && !_atEntry[successor]!.Contains(local))
            {
                ended.Add(local);
            }
        }

        if (ended.Count == 0)
        {
            return successor;
        }

        if (_edgesInto[successor] == 1)
        {
            _atStart[successor] = ended;
            return successor;
        }

        var added = new NewBlock { SuccessorCount = 1, Successor = successor };
        for (int local = _locals - 1; local >= 0; local--)
        {
            if (ended.Contains(local))
            {
                added.Items.Add(-1 - local);
            }
        }

        int number = _blockCount;
        _blocks[number] = added;
        _blockCount++;
        return number;
    }

    private Effects EffectsOfStatement(Statement statement)
    {
        var effects = new Effects();
        if (statement.Kind == StatementKind.StorageDead)
        {
            if (_held[statement.Root] >= 0)
            {
                effects.Used.Add(_held[statement.Root]);
            }

            return effects;
        }

        AddUses(ref effects, statement.FirstUse, statement.UseCount);
        if (statement.Kind == StatementKind.Split)
        {
            effects.Bound = IsTracked(statement.Root) ? statement.Root : -1;
            effects.AlsoBound = IsTracked(statement.Second) ? statement.Second : -1;
        }

        if (statement.Kind == StatementKind.Assign && IsTracked(statement.Root))
        {
            if (statement.IsWholeLocal)
            {
                effects.Bound = statement.Root;
            }
            else
            {
                effects.Used.Add(statement.Root);
            }
        }

        return effects;
    }

    private Effects EffectsOfTerminator(Block block)
    {
        var effects = new Effects();
        AddUses(ref effects, block.FirstUse, block.UseCount);
        if (block.HasDestination && IsTracked(block.Root))
        {
            if (block.IsWholeLocal)
            {
                effects.Bound = block.Root;
            }
            else
            {
                effects.Used.Add(block.Root);
            }
        }

        for (int i = 0; i < block.MoveCount; i++)
        {
            int moved = _method.Moves[block.FirstMove + i];
            if (IsTracked(moved))
            {
                effects.Moved.Add(moved);
            }
        }

        return effects;
    }

    private void AddUses(ref Effects effects, int first, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int used = _method.Uses[first + i];
            if (IsTracked(used))
            {
                effects.Used.Add(used);
            }
        }
    }
}

// Reads numbers with white space between them. After malformed input, every number is zero.
internal sealed class Input
{
    private const int MaxNumber = 100_000_000;

    private int _current = Console.Read();

    public bool HasFailed { get; private set; }

    public void Fail()
    {
        HasFailed = true;
    }

    public bool ReadBool() => Read(2) == 1;

    // The next number, which must be less than the limit.
    public int Read(int limit)
    {
        SkipSpace();
        int number = 0;
        bool hasDigits = false;
        while (!HasFailed && _current >= '0' && _current <= '9')
        {
            number = number * 10 + (_current - '0');
            hasDigits = true;
            _current = Console.Read();
            if (number >= MaxNumber)
            {
                Fail();
            }
        }

        if (!hasDigits || number >= limit || !(_current < 0 || IsSpace(_current)))
        {
            Fail();
        }

        return HasFailed ? 0 : number;
    }

    // Whether everything was read, and nothing of it was malformed.
    public bool IsAtEnd()
    {
        SkipSpace();
        return !HasFailed && _current < 0;
    }

    private void SkipSpace()
    {
        while (!HasFailed && IsSpace(_current))
        {
            _current = Console.Read();
        }
    }

    private static bool IsSpace(int c) => c == ' ' || c == '\n' || c == '\r';
}
