using SafeSharp;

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
        var locked = new Locked<Slot>(new Slot());
        return locked == null ? 1 : 0;
    }
}
