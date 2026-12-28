using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure]
    int Area();
}

sealed class Square : IShape
{
    public IShape? Inner;

    public int Area() => 1 + Inner!.Area();
}

static class Program
{
    static void Main()
    {
        var shapes = new List<IShape>();
        shapes.Add(new Square { Inner = new Square() });
        Console.Write("before ");
        Console.Write(shapes[0].Area());
    }
}
