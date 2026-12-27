using SafeSharp;

sealed class Node { public int Value; }

struct Slot
{
    public Node? Node;
    public int Count;
    public readonly int Read() => Count;
    public void Fill() { Node = new Node(); Count++; }
}

sealed class Work : IWork<Slot> { public void Run(int thread, in Slot shared) { } }

static class Program
{
    static int Main()
    {
        var slot = new Slot();
        var work = new Work();
        Threads.Run(2, in work, in slot);
        return 0;
    }
}
