using System;
using SafeSharp;

sealed class Show : IWork<int[]>
{
    public void Run(int thread, in int[] shared)
    {
        Console.WriteLine(shared.Length);
    }
}

static class Program
{
    static int Main()
    {
        var text = new int[2];
        var other = text;
        var show = new Show();
        Threads.Run(2, in show, in text);
        return other.Length;
    }
}
