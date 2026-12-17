using System;

static class Program
{
    static ulong Get(ulong x) => x;
    static int Main()
    {
        ulong a = Get(5), b = Get(0);
        Console.Write("before ");
        return (int)(a % b);
    }
}
