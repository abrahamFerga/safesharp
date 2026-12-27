using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct State
{
    public Node? Node;
    public string? Log;
    public int Step;

    public void Next() { Step++; Log += Step; if (Node == null) { Node = new Node(Step); } else { Node.Value += Step; } }
    public readonly int Value => Node == null ? -1 : Node.Value;
}

static class Program
{
    static State Make(int i) => new State { Node = i % 4 == 0 ? null : new Node(i), Log = "l", Step = i };

    static State Advance(State state) { state.Next(); return state; }

    static int Use(State state) => state.Value;

    static int Find(int limit)
    {
        for (int i = 0; ; i++)
        {
            var state = Make(i);
            if (state.Value < 0) { continue; }
            var moved = state;
            moved.Next();
            if (moved.Value > limit) { return moved.Value * 10 + i; }
        }
    }

    static int Main()
    {
        // Moved into a call in each round, and back.
        var current = Make(1);
        for (int i = 0; i < 4; i++) { current = Advance(current); }
        Console.WriteLine($"{current.Value} {current.Log} {current.Step}");

        // The last one that is kept.
        State best = default;
        for (int i = 0; i < 10; i++)
        {
            var state = Make(i * 7 % 10);
            if (state.Value == 3) { continue; }
            if (state.Value > best.Value) { best = state; }
            if (i == 8) { break; }
        }

        Console.WriteLine($"{best.Value} {best.Step}");
        Console.WriteLine(Find(9));

        // Moved right before the loop ends, so no round uses it again.
        int result = 0;
        while (true)
        {
            current.Next();
            if (current.Step > 9)
            {
                result = Use(current);
                break;
            }
        }

        Console.WriteLine(result);
        current = Make(2);
        do
        {
            var node = current.Node;
            current.Node = null;
            current.Next();
            if (node == null) { break; }
            result += node.Value;
        }
        while (current.Step < 6);
        Console.WriteLine($"{result} {current.Value} {current.Log}");

        foreach (int n in new int[] { 5, 0, 6, 9, 7 })
        {
            var outer = Make(n);
            if (n == 0) { continue; }
            for (int k = 0; k < 3; k++)
            {
                var inner = outer;
                inner.Step += k;
                outer = inner;
                if (k == n - 5) { break; }
            }

            if (n == 9) { Use(outer); break; }
            Console.WriteLine($"{outer.Step} {outer.Value}");
        }

        return 0;
    }
}
