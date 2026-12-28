using System;
using SafeSharp;

/// <summary>An error on a started thread ends the program, although the first one waits for something that never comes.</summary>
static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var never = new Channel<int>(1);
        using var worker = Threads.Start(new Wrong { Index = 3 });
        never.Receive(out int number);
        Console.WriteLine(number);
        return 0;
    }
}

struct Wrong : IJob
{
    public int Index;

    public void Run()
    {
        var numbers = new int[3];
        numbers[Index] = 1;
    }
}
