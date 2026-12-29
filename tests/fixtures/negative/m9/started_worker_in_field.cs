using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var holder = new Holder();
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

sealed class Holder
{
    public Worker? Worker;
}
