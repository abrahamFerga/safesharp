namespace SafeSharp.IR;

public static class CallGraph
{
    /// <summary>
    /// Returns, in deterministic order, the calls that close a cycle in the call graph. Uses an explicit stack so that
    /// long call chains cannot overflow the compiler's own stack.
    /// </summary>
    public static IReadOnlyList<(MethodId Caller, MirTerminator.Call Call)> FindRecursiveCalls(MirProgram program)
    {
        var calls = program.Methods
            .Select(m => m.Blocks.Select(b => b.Terminator).OfType<MirTerminator.Call>().ToArray())
            .ToArray();
        var state = new State[program.Methods.Length];
        var result = new List<(MethodId, MirTerminator.Call)>();
        var stack = new Stack<(int Method, int NextCall)>();

        for (int root = 0; root < state.Length; root++)
        {
            if (state[root] != State.Unvisited)
            {
                continue;
            }

            state[root] = State.Active;
            stack.Push((root, 0));
            while (stack.TryPop(out var frame))
            {
                if (frame.NextCall == calls[frame.Method].Length)
                {
                    state[frame.Method] = State.Done;
                    continue;
                }

                var call = calls[frame.Method][frame.NextCall];
                stack.Push((frame.Method, frame.NextCall + 1));
                int callee = call.Callee.Index;
                if (state[callee] == State.Active)
                {
                    result.Add((new MethodId(frame.Method), call));
                }
                else if (state[callee] == State.Unvisited)
                {
                    state[callee] = State.Active;
                    stack.Push((callee, 0));
                }
            }
        }

        return result;
    }

    private enum State
    {
        Unvisited,
        Active,
        Done,
    }
}
