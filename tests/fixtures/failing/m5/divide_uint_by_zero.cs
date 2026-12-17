using System;

static class Program
{
    static uint Get(uint x) => x;
    static int Main()
    {
        uint a = Get(5), b = Get(0);
        Console.Write("before ");
        return (int)(a / b);
    }
}
