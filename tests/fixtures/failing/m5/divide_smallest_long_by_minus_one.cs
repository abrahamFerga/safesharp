using System;

static class Program
{
    static long Get(long x) => x;
    static int Main()
    {
        long a = Get(long.MinValue), b = Get(-1);
        Console.Write("before ");
        return (int)(a / b);
    }
}
