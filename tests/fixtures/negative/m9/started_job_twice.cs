using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var job = new Job();
        using var first = Threads.Start(job);
        using var second = Threads.Start(job);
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
