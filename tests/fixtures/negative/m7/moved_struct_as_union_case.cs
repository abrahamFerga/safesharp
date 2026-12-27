sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

union Content(Slot, int);

static class Program
{
    static int Main()
    {
        Content content = 5;
        return content is int i ? i : 0;
    }
}
