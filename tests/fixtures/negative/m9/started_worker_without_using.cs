using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var worker = Threads.Start(new Job());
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
