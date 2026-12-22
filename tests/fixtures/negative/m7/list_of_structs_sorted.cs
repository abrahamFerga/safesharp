using System;
using System.Collections.Generic;

struct Point
{
    public int X;

    public Point(int x)
    {
        X = x;
    }
}

static class Program
{
    static void Main()
    {
        var points = new List<Point>();
        points.Sort();
    }
}
