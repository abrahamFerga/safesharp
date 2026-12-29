using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape { [Pure] double Area(); }

sealed class Square : IShape { public double Side; public Square(double side) { Side = side; } public double Area() => Side * Side; }

sealed class Circle : IShape { public double R = 1; public double Area() => 3 * R * R; }

record struct Named(IShape? Shape, string? Name, double Weight);

struct Holder { public (IShape? Shape, double Weight) Pair; public double? Extra; }

static class Program
{
    static (IShape, double) Make(int k)
    {
        if (k == 0) { return (new Square(2), 1.5); }
        return (new Circle(), -0.5);
    }

    static (IShape? A, IShape? B) MakeTwo() { var s = new Square(3); var c = new Circle(); return (s, c); }

    static (Square, int) MakeSquare() => (new Square(6), 1);

    static double Area(in IShape? s) => s == null ? -1 : s.Area();

    static void Main()
    {
        for (int i = 0; i < 2; i++)
        {
            var (s, d) = Make(i);
            Console.WriteLine($"{s.Area()} {d} {s is Square}");
            if (s is Square q) { Console.WriteLine(q.Side); }
        }

        var two = MakeTwo();
        (two.A, two.B) = (two.B, two.A);
        Console.WriteLine($"{Area(in two.A)} {Area(in two.B)}");

        IShape? x;
        IShape y;
        int n;
        double w;
        (x, n) = (new Square(5), 3);
        (y, w) = (new Circle(), n);
        Console.WriteLine($"{Area(in x)} {y.Area()} {w}");
        (x, y) = (y, new Square(1.5));
        Console.WriteLine($"{Area(in x)} {y.Area()}");

        // A tuple of a function is taken apart, and its object goes behind the interface.
        var (square, one) = MakeSquare();
        (IShape, long) t = (square, one);
        Console.WriteLine($"{t.Item1.Area()} {t.Item2} {t.Item1 is Circle}");

        var named = new Named(new Square(2.5), "sq", 0.1);
        Console.WriteLine($"{named.Shape!.Area()} {named.Name} {named.Weight}");
        named.Shape = null;
        var other = named with { Shape = new Circle(), Weight = 2 };
        var (o, name, weight) = other;
        Console.WriteLine($"{Area(in o)} {name} {weight}");

        Holder h = default;
        h.Pair = (new Square(1), 2.5);
        h.Extra ??= h.Pair.Weight;
        h.Extra += 1;
        Console.WriteLine($"{h.Pair.Shape!.Area()} {h.Extra!.Value} {h.Extra is { } e && e > 3}");

        var list = new List<IShape> { new Square(1), new Circle(), new Square(2) };
        (list[0], list[2]) = (list[2], list[0]);
        foreach (var item in list)
        {
            double? side = null;
            if (item is Square sq) { side = sq.Side; }
            Console.WriteLine(side is { } v ? $"side {v:F2}" : "none");
        }

        var array = new IShape?[] { new Square(1), null };
        (array[0], array[1]) = (array[1], array[0]);
        Console.WriteLine($"{array[0] == null} {Area(in array[1])}");
    }
}
