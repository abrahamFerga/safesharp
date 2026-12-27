sealed class Node { public int Value; }

struct Slot
{
    public Slot(Node node) { Node = node; }
    public Node Node { get; }
}

static class Program
{
    static int Main()
    {
        var slot = new Slot(new Node());
        return slot.Node.Value;
    }
}
