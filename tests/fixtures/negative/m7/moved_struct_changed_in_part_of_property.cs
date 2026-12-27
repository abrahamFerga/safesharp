sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

struct Outer { public Slot Slot; }

sealed class Shelf { public Outer Outer { get; set; } }

static class Program
{
    static int Main()
    {
        var shelf = new Shelf();
        shelf.Outer.Slot.Fill();
        return shelf.Outer.Slot.Read();
    }
}
