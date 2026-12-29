using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var channel = new Channel<Worker>(1);
        channel.Complete();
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
