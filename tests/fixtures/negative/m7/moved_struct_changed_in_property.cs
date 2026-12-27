sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf { public Slot Slot { get; set; } }

static class Program
{
    static int Main()
    {
        var shelf = new Shelf();
        shelf.Slot.Fill();
        return shelf.Slot.Read();
    }
}
