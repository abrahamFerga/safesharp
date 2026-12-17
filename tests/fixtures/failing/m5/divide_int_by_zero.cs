using System;

static class Program
{
    static int Get(int x) => x;
    static int Main()
    {
        int a = Get(5), b = Get(0);
        Console.Write("before ");
        int c = a / b;
        Console.Write("after");
        return c;
    }
}
