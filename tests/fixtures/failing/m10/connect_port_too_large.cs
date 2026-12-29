using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        using var connection = Connection.Open("no address", 65536, 1000, out _);
        return 0;
    }
}
