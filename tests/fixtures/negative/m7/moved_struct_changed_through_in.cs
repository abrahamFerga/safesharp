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
    static int Run(in Slot slot) { slot.Fill(); return slot.Read(); }

    static int Main()
    {
        var slot = new Slot();
        return Run(in slot);
    }
}
