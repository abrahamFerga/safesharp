using System;

static class Program
{
    static int Get(int x) => x;
    static int Main()
    {
        int a = Get(int.MinValue), b = Get(-1);
        Console.Write("before ");
        return a / b;
    }
}
