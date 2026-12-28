using System;
using System.Collections.Generic;

record struct R(int X, string? S);

sealed class Box { public (int, string) T = (1, "a"); public int? N; }

static class Program
{
    static void Main()
    {
        var a = new int?[] { 1, null };
        var t = new (int, string?)[] { (1, "a"), (2, null) };
        var r = new R[] { new R(1, "x") };
        var boxes = new List<Box> { new Box() };
        int i = 0;
        int j = 1;
        Console.WriteLine($"{a[i] is null} {a[i] is > 0} {a[j] is { } q && q > 1} {a[i] is not 5} {a[i] == a[j]} {a[i] + a[j] == null} {a[j] ?? 6} {a[i].HasValue} {a[i]!.Value} {a[i].GetValueOrDefault()}");
        a[j] ??= 5;
        a[i]++;
        a[i] += a[j];
        Console.WriteLine($"{a[i]!.Value} {(-a[j])!.Value} {(long)a[i]!}");
        Console.WriteLine($"{t[i] == t[j]} {t[i] == (1, "a")} {r[i] == r[i]} {r[i] with { X = 2 } == r[i]} {t[i].Item2 == null} {t[i].Item1}");
        var (x, y) = t[j];
        (x, y) = r[i];
        (t[i].Item1, r[i].X) = (r[i].X, t[j].Item1);
        t[i] = t[j];
        Console.WriteLine($"{x} {y} {t[i].Item1} {r[i].X}");
        Console.WriteLine($"{boxes[i].T == (1, "a")} {boxes[i].N is null} {boxes[i].T.Item2.Length}");
        boxes[i].N ??= 3;
        boxes[i].T.Item2 += "b";
        boxes[i].N += 3;
        var u = boxes[i].T;
        Console.WriteLine($"{boxes[i].N!.Value} {u.Item2} {u == boxes[i].T}");
        foreach (var (p, s) in t)
        {
            Console.WriteLine($"{p}{s}");
        }

        foreach (var (p, s) in r)
        {
            Console.WriteLine($"{p}{s}");
        }

        foreach (var n in a)
        {
            Console.WriteLine(n is { } v ? v : -1);
        }
    }
}
