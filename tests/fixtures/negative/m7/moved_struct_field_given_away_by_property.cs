sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Shelf
{
    private Slot _slot;
    public Slot Current => _slot;
    public void Fill() { _slot.Fill(); }
}

static class Program
{
    static int Main()
    {
        var shelf = new Shelf();
        shelf.Fill();
        return shelf.Current.Read();
    }
}
