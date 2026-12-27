using System.Collections.Generic;

sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

static class Program
{
    static int Main()
    {
        var slots = new Dictionary<int, Slot>();
        return slots.Count;
    }
}
