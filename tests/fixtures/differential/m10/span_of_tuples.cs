using System;

readonly record struct Pair(int A, int B);

static class Program
{
    static int Total(ReadOnlySpan<(int Count, int Price)> items)
    {
        int total = 0;
        foreach (var (count, price) in items)
        {
            total += count * price;
        }

        return total;
    }

    static int Known(ReadOnlySpan<int?> values)
    {
        int known = 0;
        foreach (int? value in values)
        {
            known += value.HasValue ? 1 : 0;
        }

        return known;
    }

    static int Main()
    {
        (int, int)[] a = { (1, 2), (3, 4), (5, 6) };
        Span<(int, int)> s = a;
        s[1].Item1 = 9;
        s[2] = (7, 8);
        var (x, y) = s[1];
        (x, s[0].Item2) = (y, x);
        Console.WriteLine($"{x} {y} {s[0].Item2} {s[1].Item1} {s[2].Item2} {Total(s)} {Total(s.Slice(1))}");

        foreach (ref var item in s)
        {
            item.Item1++;
            item = (item.Item2, item.Item1);
        }

        foreach (ref readonly var item in s.Slice(1))
        {
            Console.WriteLine(item.Item1 * 100 + item.Item2);
        }

        // The parts are copies.
        foreach (var (first, second) in s)
        {
            int sum = first;
            sum += second;
            Console.WriteLine($"{first} {second} {sum}");
        }

        s[0] = (0, 0);
        s[2].Item1 = 50;

        foreach ((int first, long second) in s)
        {
            Console.WriteLine(first + second);
        }

        foreach (var (first, _) in s.Slice(1, 1))
        {
            Console.WriteLine(first);
        }

        Pair[] pairs = { new(1, 2), new(3, 4) };
        foreach (var (p, q) in pairs.AsSpan())
        {
            Console.WriteLine(p - q);
        }

        ((int, int), string?)[] nested = { ((1, 2), "a"), ((3, 4), null) };
        foreach (var ((p, q), text) in nested.AsSpan())
        {
            Console.WriteLine($"{p}{q}{text ?? "-"}");
        }

        int?[] n = { 1, null, 3 };
        Span<int?> t = n;
        t[0] = null;
        t[1] = 5;
        t[2]++;
        Console.WriteLine($"{(t[0] is null ? 1 : 0)} {t[1]!.Value + (t[2] ?? 0)} {Known(t)} {Known(t.Slice(1))} {Known([null, 2])}");
        foreach (ref int? value in t)
        {
            value ??= 7;
        }

        Console.WriteLine($"{t[0]!.Value} {t[1]!.Value}");
        t.Clear();
        Console.WriteLine(Known(t));

        Span<(int, bool)> made = stackalloc (int, bool)[2];
        made[1] = (1, true);
        Console.WriteLine($"{made[0].Item1 + made[1].Item1} {(made[0].Item2 ? 1 : 0)}");

        Console.WriteLine($"{s.IndexOf((0, 0))} {s.IndexOf((50, 8))} {(s.Contains((0, 1)) ? 1 : 0)} {(s.SequenceEqual(s) ? 1 : 0)} {(s.Slice(1).SequenceEqual([(4, 10), (50, 8)]) ? 1 : 0)}");
        int?[] w = { 1, null, 2 };
        int? none = null;
        Console.WriteLine($"{w.AsSpan().IndexOf(none)} {w.AsSpan().IndexOf(2)} {(w.AsSpan().SequenceEqual([1, null, 2]) ? 1 : 0)} {(w.AsSpan().SequenceEqual([1, 0, 2]) ? 1 : 0)}");
        (double, int)[] d = { (0.0, 1), (double.NaN, 1) };
        Console.WriteLine($"{d.AsSpan().IndexOf((double.NaN, 1))} {d.AsSpan().IndexOf((-0.0, 1))}");
        Console.WriteLine($"{pairs.AsSpan().IndexOf(new Pair(3, 4))} {nested.AsSpan().IndexOf(((3, 4), null))} {nested.AsSpan().IndexOf(((1, 2), "b"))}");

        (int, string?)[] copy = { (1, "one"), (2, null) };
        (int, string?)[] other = copy.AsSpan().ToArray();
        copy.AsSpan(1).CopyTo(other);
        Console.WriteLine($"{other[0].Item2 ?? "-"} {other[0].Item1}");
        copy.AsSpan().Fill((3, "three"));
        Console.WriteLine(copy[0].Item2 ?? "-");
        return 0;
    }
}
