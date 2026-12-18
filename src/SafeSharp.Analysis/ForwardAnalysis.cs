using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>Fixed point of a forward dataflow problem over the control flow graph of a method.</summary>
internal static class ForwardAnalysis
{
    /// <summary>
    /// Returns the state at the start of every block. Blocks are visited in reverse postorder: without loops, every
    /// block then sees its final state on the first visit.
    /// </summary>
    /// <param name="join">
    /// Merges the second state into the first, and returns the first instance itself if nothing changes. It must be
    /// monotone over finitely many states, otherwise the iteration does not end.
    /// </param>
    /// <param name="refine">What is also known if a block ends with the jump to its n-th successor, starting at 0.</param>
    public static TState[] Solve<TState>(
        MirMethod method,
        TState entry,
        Func<TState, MirBlock, TState> transfer,
        Func<TState, TState, TState> join,
        Func<TState, MirBlock, int, TState>? refine = null)
        where TState : class
    {
        var atEntry = new TState?[method.Blocks.Length];
        atEntry[0] = entry;
        var queued = new bool[atEntry.Length];
        int[] order = ReversePostorder(method);
        var worklist = new PriorityQueue<int, int>([(0, order[0])]);
        queued[0] = true;
        while (worklist.TryDequeue(out int index, out _))
        {
            queued[index] = false;
            var atExit = transfer(atEntry[index]!, method.Blocks[index]);
            foreach (var (position, successor) in method.Blocks[index].Terminator.Successors.Index())
            {
                var incoming = refine is null ? atExit : refine(atExit, method.Blocks[index], position);
                var previous = atEntry[successor.Index];
                var joined = previous is null ? incoming : join(previous, incoming);
                if (!ReferenceEquals(previous, joined))
                {
                    atEntry[successor.Index] = joined;
                    if (!queued[successor.Index])
                    {
                        queued[successor.Index] = true;
                        worklist.Enqueue(successor.Index, order[successor.Index]);
                    }
                }
            }
        }

        return [.. atEntry.Select((state, i) =>
            state ?? throw new InvalidOperationException($"{method.Name} {new BlockId(i)} is unreachable."))];
    }

    /// <summary>The position of every block in a reverse postorder of the control flow graph.</summary>
    private static int[] ReversePostorder(MirMethod method)
    {
        var order = new int[method.Blocks.Length];
        var visited = new bool[method.Blocks.Length];
        int next = method.Blocks.Length;
        var path = new Stack<(int Block, IEnumerator<BlockId> Successors)>();
        Enter(0);
        while (path.TryPeek(out var top))
        {
            if (!top.Successors.MoveNext())
            {
                order[top.Block] = --next;
                path.Pop();
            }
            else if (!visited[top.Successors.Current.Index])
            {
                Enter(top.Successors.Current.Index);
            }
        }

        return order;

        void Enter(int block)
        {
            visited[block] = true;
            path.Push((block, method.Blocks[block].Terminator.Successors.GetEnumerator()));
        }
    }
}
