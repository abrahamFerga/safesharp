using System.Collections.Generic;

sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf { public Queue<Slot> Slots = new Queue<Slot>(); }

static class Program
{
    static int Main()
    {
        return new Shelf().Slots.Count;
    }
}
