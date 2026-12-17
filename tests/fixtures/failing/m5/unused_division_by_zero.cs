using System;

static class Program
{
    static int Get(int x) => x;
    static int Main()
    {
        int b = Get(0);
        Console.Write("before ");
        int unused = 1 / b;
        return 0;
    }
}
