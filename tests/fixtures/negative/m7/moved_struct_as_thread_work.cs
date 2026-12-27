using SafeSharp;

sealed class Node { public int Value; }

struct Work : IWork<int>
{
    public Node? Node;
    public readonly void Run(int thread, in int shared) { }
}

static class Program
{
    static int Main()
    {
        var work = new Work();
        int shared = 0;
        Threads.Run(2, in work, in shared);
        return 0;
    }
}
