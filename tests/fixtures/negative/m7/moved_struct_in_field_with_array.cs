sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf { public Slot[]? Slots; }

static class Program
{
    static int Main()
    {
        return new Shelf().Slots == null ? 0 : 1;
    }
}
