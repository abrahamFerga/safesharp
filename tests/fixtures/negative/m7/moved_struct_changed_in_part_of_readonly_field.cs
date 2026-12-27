sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

struct Outer { public Slot Slot; }

sealed class Shelf
{
    private readonly Outer _outer;
    public int Run() { _outer.Slot.Fill(); return _outer.Slot.Read(); }
}

static class Program
{
    static int Main()
    {
        return new Shelf().Run();
    }
}
