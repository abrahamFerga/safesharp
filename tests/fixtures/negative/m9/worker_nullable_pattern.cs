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
        using Worker? worker = Threads.Start(new Job());
        if (worker is { } started)
        {
            return 1;
        }

        return 0;
    }
}
