using System;

static class Program
{
    static long Get(long x) => x;
    static int Main()
    {
        long a = Get(5), b = Get(0);
        Console.Write("before ");
        return (int)(a / b);
    }
}
