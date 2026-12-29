using System;
using SafeSharp;

sealed class Job : IJob
{
    private readonly Action _action;

    public Job(Action action)
    {
        _action = action;
    }

    public void Run()
    {
        _action();
    }
}

static class Program
{
    static int Main()
    {
        using var worker = Threads.Start(new Job(() => Console.WriteLine("job")));
        return 0;
    }
}
