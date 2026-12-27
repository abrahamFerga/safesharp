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
    static T Same<T>(T value) => value;

    static int Main()
    {
        return Same(new Slot()).Count;
    }
}
