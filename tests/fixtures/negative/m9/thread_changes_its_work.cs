using SafeSharp;

sealed class Counter : IWork<int>
{
    public int Count;

    public void Run(int thread, in int shared)
    {
        Count += shared;
    }
}

static class Program
{
    static int Main()
    {
        var counter = new Counter();
        int step = 1;
        Threads.Run(4, in counter, in step);
        return counter.Count;
    }
}
