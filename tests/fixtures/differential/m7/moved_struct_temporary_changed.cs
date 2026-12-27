using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Counter
{
    public Node? Node;
    public int Count;
    public Counter(Node? node, int count) { Node = node; Count = count; }
    public int Next() { Count++; if (Node != null) { Node.Value += Count; } return Count + (Node == null ? 0 : Node.Value); }
    public Node? Take() { var node = Node; Node = null; return node; }
    public int Last { get { Count += 10; return Count; } }
}

static class Program
{
    static Counter Make(int value) => new Counter(new Node(value), 1);

    static int Main()
    {
        // The result of a method or a constructor is no copy of anything.
        Console.WriteLine($"{Make(3).Next()} {new Counter(null, 4).Next()} {new Counter { Count = 6 }.Next()}");
        Console.WriteLine(Make(5).Last);
        Console.WriteLine(Make(7).Take()!.Value);
        Make(8).Next();
        Make(9).Take();
        for (int i = 0; i < 3; i++) { Console.WriteLine((i == 1 ? Make(i) : new Counter(null, i)).Next()); }
        return 0;
    }
}
