using System;
using System.Collections.Generic;

record struct Point(double X, float Y);

record struct Nested(double? X, (double, int) Pair);

static class Program
{
    static void Main()
    {
        double nan = double.NaN;
        double other = double.NaN;
        double zero = 0.0;
        double negative = -zero;

        // The elements of a tuple are compared with ==, those of a record as Equals does.
        Console.WriteLine($"{(nan, 1) == (other, 1)} {(nan, 1) != (other, 1)} {(zero, 1f) == (negative, 1f)}");
        Console.WriteLine($"{new Point(nan, 1) == new Point(other, 1)} {new Point(zero, 0) == new Point(negative, 0)} {new Point(1, 2) != new Point(1, 3)}");
        Console.WriteLine($"{new Point(1, float.NaN).Equals(new Point(1, float.NaN))}");
        Console.WriteLine($"{new Nested(nan, (nan, 1)) == new Nested(other, (other, 1))} {new Nested(null, (negative, 1)) == new Nested(null, (zero, 1))} {new Nested(null, (1, 1)) == new Nested(0, (1, 1))}");

        double? a = nan;
        double? b = negative;
        double? c = zero;
        double? d = null;
        double? e = other;
        Console.WriteLine($"{a == e} {a != e} {b == c} {a < b} {a >= d} {(a, 1) == (e, 1)} {(b, d) == (c, d)}");

        var list = new List<(double, float)> { (nan, 1), (negative, 2) };
        Console.WriteLine($"{list.IndexOf((other, 1))} {list.Contains((zero, 2))} {new List<double?> { null, nan }.IndexOf(other)}");
        Console.WriteLine($"{negative} {b!.Value} {(b * 2)!.Value:F1} {(c / zero)!.Value} {(-c)!.Value}");

        float? f = 0.1f;
        double? wide = f;
        f *= 3;
        f++;
        Console.WriteLine($"{wide!.Value} {f!.Value} {((int?)2.9)!.Value}");
        (double, double?) pair = (1, f);
        pair.Item1 /= 3;
        Console.WriteLine($"{pair.Item1} {pair.Item2!.Value}");
        var (q, r) = (1.5, 2.5f);
        (q, r) = (r, (float)q);
        Console.WriteLine($"{q} {r}");
    }
}
