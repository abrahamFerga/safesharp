using System;

static class Program
{
    static void Make(out int x, int y) { x = y; } static int Get(string name, int x) { Console.Write(name); return x; }
    static int Main()
    {
        var a = new int[2];
        Console.Write("before ");
        Make(out a[Get("index ", 2)], Get("argument ", 1));
        return 0;
    }
}
