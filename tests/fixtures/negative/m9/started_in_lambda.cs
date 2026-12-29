using System;
using SafeSharp;

sealed class Job : IJob
{
    public void Run()
    {
        Console.WriteLine("job");
    }
}

static class Program
{
    static int Main()
    {
        var job = new Job();
        Action start = () =>
        {
            using var worker = Threads.Start(job);
        };
        start();
        return 0;
    }
}
