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
        Slot? slot = null;
        return slot == null ? 0 : 1;
    }
}
