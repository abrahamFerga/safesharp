using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var channel = new Channel<Job>(1);
        var job = new Job();
        channel.Send(job);
        Console.WriteLine(job.Numbers[0]);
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
