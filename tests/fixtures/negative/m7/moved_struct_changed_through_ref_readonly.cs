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
        var slot = new Slot();
        ref readonly Slot lent = ref slot;
        lent.Fill();
        return lent.Read();
    }
}
