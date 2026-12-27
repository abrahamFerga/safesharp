sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    private int _count;
    public int Next { get { _count++; return _count; } }
}

sealed class Shelf
{
    private readonly Slot _slot;
    public int Run() => _slot.Next;
}

static class Program
{
    static int Main()
    {
        return new Shelf().Run();
    }
}
