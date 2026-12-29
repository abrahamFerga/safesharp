using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var worker = Threads.Start(new Job());
        worker.Dispose();
        return 0;
    }
}

sealed class Job : IJob
{
    public int[] Numbers = new int[3];

    public void Run()
    {
        Numbers[0]++;
    }
}
