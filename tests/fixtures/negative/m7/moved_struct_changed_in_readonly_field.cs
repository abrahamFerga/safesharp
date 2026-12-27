sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf
{
    private readonly Slot _slot;
    public int Run() { _slot.Fill(); return _slot.Read(); }
}

static class Program
{
    static int Main()
    {
        return new Shelf().Run();
    }
}
