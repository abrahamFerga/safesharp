using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        using var listener = Listener.Open("127.0.0.1", -1, 1000, out _);
        return 0;
    }
}
