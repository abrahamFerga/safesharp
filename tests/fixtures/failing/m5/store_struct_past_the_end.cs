using System;

struct Point { public int X; public void Set(int x) { X = x; } }

static class Program
{
    static int Main()
    {
        var a = new Point[2]; a[1].X = 1; Console.Write("before "); a[a[1].X + 1] = new Point { X = 5 }; return 0;
    }
}
