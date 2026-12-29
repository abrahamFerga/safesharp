using System;
using System.Collections.Generic;

sealed class Table
{
    private int[] _items = { 4, 2, 3, 1 };
    private readonly int[] _fixed = { 9, 8 };
    private int _count = 3;

    private ReadOnlySpan<int> Used => _items.AsSpan(0, _count);

    public int Run(Func<int, int> f) => f(_count);

    public int CountWith(Predicate<int> keep)
    {
        int count = 0;
        foreach (int x in Used)
        {
            count += keep(x) ? 1 : 0;
        }

        return count;
    }

    public void Work()
    {
        Action convert = () =>
        {
            Span<int> all = _items;
            all[0]++;
        };
        convert();
        Action loop = () =>
        {
            foreach (ref int x in _items.AsSpan(1))
            {
                x *= 2;
            }
        };
        loop();
        Action split = () =>
        {
            SafeSharp.Spans.Split(_items.AsSpan(), 2, out var left, out var right);
            (left[0], right[1]) = (right[1], left[0]);
        };
        split();
        Action create = () => new Span<int>(_items, 1, 2).Fill(7);
        create();
        _items[3]++;
        Func<int> sum = () =>
        {
            int total = 0;
            foreach (int x in Used)
            {
                total += x;
            }

            return total;
        };
        Console.WriteLine(sum());
        Action sort = () => _items.AsSpan().Sort((x, y) => (y - x) * _fixed[1]);
        sort();
        Console.WriteLine($"{_items[0]} {_items[1]} {_items[2]} {_items[3]} {CountWith(x => x > 6)}");
    }
}

static class Program
{
    static void Change(Span<int> span, Func<int, int> f)
    {
        for (int i = 0; i < span.Length; i++)
        {
            span[i] = f(span[i]);
        }
    }

    static void Each<T>(ReadOnlySpan<T> span, Action<T> f)
        where T : unmanaged
    {
        foreach (T x in span)
        {
            f(x);
        }
    }

    static int Main()
    {
        new Table().Work();
        int[] a = { 1, 2, 3 };
        int[] b = { 10, 20 };
        Change(a, x => x + b[1]);
        Change(a.AsSpan(1), x => x + b.Length);
        var list = new List<int>();
        Each<int>(a, x => list.Add(x));
        Each<(int, int)>([(1, 2), (3, 4)], p => list.Add(p.Item1 * p.Item2));
        foreach (int x in list)
        {
            Console.WriteLine(x);
        }

        // A lambda with a span of what another lambda captured, too.
        Func<int, int> at = i => a.AsSpan(1)[i];
        Func<int, int> twice = i => at(i) + b.AsSpan().ToArray()[i];
        Console.WriteLine(twice(1) + at(0));
        string text = "hello";
        Func<char, int> find = c => text.AsSpan(1).IndexOf(c);
        Console.WriteLine(find('l'));
        return 0;
    }
}
