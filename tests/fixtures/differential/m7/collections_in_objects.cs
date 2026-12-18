using System;
using System.Collections.Generic;

struct Point
{
    public int X;
    public int Y;

    public Point(int x, int y)
    {
        X = x;
        Y = y;
    }
}

sealed class Shape
{
    public Shape? Next;
    public List<int>? Marks;
    private List<Point> _points = new();

    public List<Point> Extra { get; set; } = new List<Point>(2);

    public int Count => _points.Count + Extra.Count;

    public void Add(int x, int y) => _points.Add(new Point(x, y));

    public int Sum()
    {
        int sum = 0;
        foreach (var point in _points)
        {
            foreach (var other in _points)
            {
                sum += point.X * other.Y;
            }
        }

        return sum;
    }

    public List<int>? TakeMarks()
    {
        var marks = Marks;
        Marks = null;
        return marks;
    }
}

static class Program
{
    static List<T> Repeat<T>(T value, int count)
        where T : unmanaged
    {
        var list = new List<T>(count);
        for (int i = 0; i < count; i++)
        {
            list.Add(value);
        }

        return list;
    }

    static T Last<T>(in List<T> list)
        where T : unmanaged => list[list.Count - 1];

    static int Total(List<int> list)
    {
        int total = 0;
        foreach (int item in list)
        {
            total += item;
        }

        return total;
    }

    static void Main()
    {
        var shape = new Shape { Marks = new() { 3, 4, 5 }, Next = new Shape() };
        shape.Add(1, 2);
        shape.Add(3, 4);
        shape.Extra.Add(new Point(5, 6));
        shape.Next!.Add(7, 8);
        Console.WriteLine($"{shape.Count} {shape.Sum()} {shape.Next!.Sum()} {shape.Extra[0].Y}");

        var marks = shape.TakeMarks();
        Console.WriteLine($"{shape.Marks == null} {shape.TakeMarks() is null}");
        if (marks != null)
        {
            marks[1]++;
            marks[2] *= 2;
            Console.WriteLine($"{marks.Count} {marks.Capacity} {Total(marks)}");
        }

        foreach (char c in Repeat('x', 3))
        {
            Console.Write(c);
        }

        var points = Repeat(new Point(9, 10), 5);
        Console.WriteLine($" {Last(in points).Y} {Repeat(2.5, 2)[1] == 2.5}");
        shape.Extra = points;
        Console.WriteLine(shape.Count);
    }
}
