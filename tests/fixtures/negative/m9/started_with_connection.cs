using System;
using SafeSharp;

sealed class Job : IJob
{
    private readonly Connection? _connection;

    public void Run()
    {
        Console.WriteLine(_connection == null);
    }
}

static class Program
{
    static int Main()
    {
        using var worker = Threads.Start(new Job());
        return 0;
    }
}
