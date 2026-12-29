using SafeSharp;

sealed class Item
{
    public int Number;
}

sealed class Job : IJob
{
    public void Run()
    {
    }
}

static class Program
{
    static int Main()
    {
        var (worker, number) = (Threads.Start(new Job()), 2);
        return number;
    }
}
