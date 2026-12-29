using System;
using System.Collections.Generic;

enum Color
{
    Red,
    Blue,
}

sealed class Point : IEquatable<Point>
{
    private readonly bool _isFast;
    private readonly int _x;
    private readonly string? _name;

    public Point(int x, string? name, bool isFast)
    {
        _x = x;
        _name = name;
        _isFast = isFast;
    }

    public bool Equals(Point? other) => other != null && _x == other._x && _name == other._name;

    public sealed override bool Equals(object? other) => other is Point point && Equals(point);

    public sealed override int GetHashCode()
    {
        if (_isFast)
        {
            return HashCode.Combine(_x, _name);
        }

        var hash = new HashCode();
        hash.Add(_x);
        hash.Add(_name);
        return hash.ToHashCode();
    }
}

static class Program
{
    static void Main()
    {
        var h = new HashCode();
        h.Add(1);
        Console.Write(h.ToHashCode() == HashCode.Combine(1) ? "1 " : "- ");
        h.Add("two");
        Console.Write(h.ToHashCode() == HashCode.Combine(1, "two") ? "2 " : "- ");
        h.Add('3');
        Console.Write(h.ToHashCode() == HashCode.Combine(1, "two", '3') ? "3 " : "- ");
        h.Add(4L);
        Console.Write(h.ToHashCode() == HashCode.Combine(1, "two", '3', 4L) ? "4 " : "- ");
        h.Add(true);
        Console.Write(h.ToHashCode() == HashCode.Combine(1, "two", '3', 4L, true) ? "5 " : "- ");
        h.Add(Color.Blue);
        Console.Write(h.ToHashCode() == HashCode.Combine(1, "two", '3', 4L, true, Color.Blue) ? "6 " : "- ");
        string? nothing = null;
        h.Add(nothing);
        Console.WriteLine(h.ToHashCode() == HashCode.Combine(1, "two", '3', 4L, true, Color.Blue) ? "-" : "7");
        Console.WriteLine(HashCode.Combine(1, 2) == HashCode.Combine(2, 1));
        Console.WriteLine(HashCode.Combine(nothing) == HashCode.Combine((string?)null));

        var points = new HashSet<Point>();
        for (int i = 0; i < 100; i++)
        {
            points.Add(new Point(i, i % 3 == 0 ? null : $"{i}", i % 2 == 0));
        }

        int found = 0;
        for (int i = 0; i < 100; i++)
        {
            found += points.Contains(new Point(i, i % 3 == 0 ? null : $"{i}", i % 2 == 1)) ? 1 : 0;
        }

        Console.WriteLine($"{found} {points.Count}");
    }
}
