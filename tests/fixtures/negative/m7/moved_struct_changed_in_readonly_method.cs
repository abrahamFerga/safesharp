sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
    public readonly int Broken() { Fill(); return Count; }
}

static class Program
{
    static int Main()
    {
        return new Slot().Broken();
    }
}
