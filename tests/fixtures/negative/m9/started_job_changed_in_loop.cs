using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var job = new Job();
        for (int i = 0; i < 2; i++)
        {
            using var worker = Threads.Start(job);
        }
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
