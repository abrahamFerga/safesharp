using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var channel = new Channel<int>(0);
        channel.Complete();
        return 0;
    }
}
