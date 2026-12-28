using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var connection = Connection.Open("127.0.0.1", 80, 1000, out _);
        return 0;
    }
}
