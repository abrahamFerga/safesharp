using System;
using System.Collections.Generic;

struct Point
{
    private int _x;

    public int Get() => ++_x;
}

static class Program
{
    static void Main()
    {
        var p = new Point();
        Func<int> f = p.Get;
        Console.WriteLine(f());
    }
}
