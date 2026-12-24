using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// The blocks of a method that a forward analysis still has to visit. The next one is always the first in reverse postorder,
// so that most predecessors of a block come before it. That is the order of ForwardAnalysis.cs of the compiler.
internal sealed class WorkList
{
    // The position of each block in that order, and the block at each position.
    private readonly int[] _positions;
    private readonly int[] _blocks;
    private readonly bool[] _isPending;

    // The positions of the pending blocks: every number is at most the two at twice its index and one or two more.
    private readonly List<int> _heap = new();

    // Starts with the entry block.
    public WorkList(in Mir mir, MethodInfo method)
    {
        _positions = new int[method.BlockCount];
        _blocks = new int[method.BlockCount];
        _isPending = new bool[method.BlockCount];
        int next = method.BlockCount;
        var isVisited = new bool[method.BlockCount];
        var path = new Stack<int>();
        var visited = new Stack<int>();
        path.Push(0);
        visited.Push(0);
        isVisited[0] = true;
        while (path.TryPop(out int block))
        {
            int successor = visited.Pop();
            var current = mir.Blocks[method.FirstBlock + block];
            if (successor == Mir.SuccessorCount(current))
            {
                next--;
                _positions[block] = next;
                _blocks[next] = block;
                continue;
            }

            path.Push(block);
            visited.Push(successor + 1);
            int target = Mir.Successor(current, successor);
            if (!isVisited[target])
            {
                isVisited[target] = true;
                path.Push(target);
                visited.Push(0);
            }
        }

        _heap.Add(_positions[0]);
        _isPending[_positions[0]] = true;
    }

    public void Add(int block)
    {
        int position = _positions[block];
        if (_isPending[position])
        {
            return;
        }

        _isPending[position] = true;
        int at = _heap.Count;
        _heap.Add(position);
        while (at > 0 && _heap[(at - 1) / 2] > position)
        {
            _heap[at] = _heap[(at - 1) / 2];
            at = (at - 1) / 2;
        }

        _heap[at] = position;
    }

    public bool TryTake(out int block)
    {
        block = -1;
        if (_heap.Count == 0)
        {
            return false;
        }

        int first = _heap[0];
        int last = _heap[_heap.Count - 1];
        _heap.RemoveAt(_heap.Count - 1);
        int at = 0;
        while (2 * at + 1 < _heap.Count)
        {
            int child = 2 * at + 1;
            if (child + 1 < _heap.Count && _heap[child + 1] < _heap[child])
            {
                child++;
            }

            if (_heap[child] >= last)
            {
                break;
            }

            _heap[at] = _heap[child];
            at = child;
        }

        if (_heap.Count > 0)
        {
            _heap[at] = last;
        }

        _isPending[first] = false;
        block = _blocks[first];
        return true;
    }
}
