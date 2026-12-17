using System;

static class Program
{
    static int Get(string name, int x) { Console.Write(name); return x; }
    static int Main()
    {
        return Get("left ", 1) / Get("right ", 0) + Get("never ", 1);
    }
}
