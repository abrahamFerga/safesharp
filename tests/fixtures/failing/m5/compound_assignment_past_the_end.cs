using System;

static class Program
{
    static int Get(string name, int x) { Console.Write(name); return x; }
    static int Main()
    {
        var a = new int[2];
        Console.Write("before ");
        a[Get("index ", 2)] += Get("value ", 1);
        return 0;
    }
}
