using System;
using SafeSharp;

sealed class Any<T> : IWork<T>
{
    public void Run(int thread, in T shared)
    {
        Console.WriteLine(thread);
    }
}

static class Program
{
    static int Main()
    {
        var any = new Any<Listener>();
        Console.WriteLine(any == null);
        return 0;
    }
}
