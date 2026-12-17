using System;

struct Point { public int X; public void Set(int x) { X = x; } }

static class Program
{
    static int Get(string name, int x) { Console.Write(name); return x; }
    static int Main()
    {
        var a = new Point[2];
        Console.Write("before ");
        a[Get("index ", 2)].Set(Get("argument ", 1));
        return 0;
    }
}
