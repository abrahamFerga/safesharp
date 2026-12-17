using System;

static class Program
{
    static int Get(int x) => x;
    static int Main()
    {
        Console.Write("before ");
        return ""[Get(0)];
    }
}
