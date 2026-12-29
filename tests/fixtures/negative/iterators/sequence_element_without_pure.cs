using System;
using System.Collections;
using System.Collections.Generic;

internal interface IShape
{
    int Area();
}

internal sealed class Square : IShape
{
    public int Side = 2;
    public int Area() => Side * Side;
}

internal static class Program
{
    private static int Total<T>(IEnumerable<T> shapes) where T : IShape
    {
        int total = 0;
        foreach (var shape in shapes)
        {
            total += shape.Area();
        }

        return total;
    }

    private static void Main()
    {
        var squares = new List<Square> { new Square() };
        Console.WriteLine(Total(squares));
    }
}
