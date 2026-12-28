using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        using var connection = Connection.Open("127.0.0.1", 80, 0, out _);
        return 0;
    }
}
