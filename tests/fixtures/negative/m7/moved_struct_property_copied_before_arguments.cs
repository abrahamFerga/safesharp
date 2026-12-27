sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Plus(int value) => Count + value;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf
{
    public Slot Slot { get; set; }
    public int Reset() { Slot = new Slot { Count = 7 }; return 1; }
}

static class Program
{
    static int Main()
    {
        var shelf = new Shelf();
        return shelf.Slot.Plus(shelf.Reset());
    }
}
