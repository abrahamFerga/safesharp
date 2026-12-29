using System;
using SafeSharp;

sealed class Buffer
{
    private int[] _items = new int[4];
    private int _count;

    public Span<int> Used() => _items.AsSpan(0, _count);

    public ReadOnlySpan<int> Shown() => new ReadOnlySpan<int>(_items, 0, _count);

    public ReadOnlySpan<int> All => _items;

    public void Add(ReadOnlySpan<int> values)
    {
        foreach (int value in values)
        {
            if (_count == _items.Length)
            {
                int[] larger = new int[_items.Length * 2];
                _items.AsSpan().CopyTo(larger);
                _items = larger;
            }

            _items[_count] = value;
            _count++;
        }
    }
}

struct Point
{
    public int X;
    public double Y;
}

static class Program
{
    static int Log(int value)
    {
        Console.Write($"<{value}>");
        return value;
    }

    static void Sort(Span<int> s)
    {
        if (s.Length < 2)
        {
            return;
        }

        int pivot = s[s.Length - 1];
        int at = 0;
        for (int i = 0; i < s.Length - 1; i++)
        {
            if (s[i] < pivot)
            {
                int swapped = s[i];
                s[i] = s[at];
                s[at] = swapped;
                at++;
            }
        }

        int last = s[at];
        s[at] = pivot;
        s[s.Length - 1] = last;
        Sort(s.Slice(0, at));
        Sort(s.Slice(at + 1));
    }

    static T Last<T>(ReadOnlySpan<T> s) where T : unmanaged => s[s.Length - 1];

    static void Set<T>(Span<T> s, T value) where T : unmanaged
    {
        for (int i = 0; i < s.Length; i++)
        {
            s[i] = value;
        }
    }

    static Span<int> Longer(Span<int> a, Span<int> b) => a.Length >= b.Length ? a : b;

    static int Find(ReadOnlySpan<int> s, int value)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    static int Main()
    {
        var buffer = new Buffer();
        buffer.Add([5, 3, 9]);
        buffer.Add(new int[] { 1, 7, 2 });
        Console.WriteLine(buffer.Used().Length);
        Sort(buffer.Used());
        foreach (ref readonly int x in buffer.Shown())
        {
            Console.Write($"{x} ");
        }

        Console.WriteLine(buffer.All.Length);
        Console.WriteLine(Last(buffer.Shown()));
        buffer.Used()[0] = 10;
        buffer.Used()[1] += 5;
        buffer.Used()[1]++;
        Console.WriteLine(buffer.Shown()[0] + buffer.Shown()[1]);

        Point[] points = new Point[3];
        Span<Point> some = points.AsSpan(1);
        some[0].X = 4;
        some[1].Y = 2.5;
        foreach (ref Point p in some)
        {
            p.X += 1;
        }

        Console.WriteLine(points[1].X + points[2].X);
        Console.WriteLine(points[2].Y == 2.5);

        Span<int> a = stackalloc int[] { 1, 2, 3 };
        Span<int> b = stackalloc[] { 4, 5 };
        Longer(a, b)[2] = 8;
        Console.WriteLine(a[2]);
        Set(b, 6);
        Set<int>(a.Slice(1), Log(7));
        Console.WriteLine($"{a[0]} {a[1]} {a[2]} {b[0]} {b[1]}");
        a[Log(0)] = Log(5);
        a[Log(1)] += Log(2);
        a.Slice(Log(1), Log(2))[Log(0)] = Log(11);
        Console.WriteLine($"{a[0]} {a[1]}");

        bool[] flags = { true, false };
        Span<bool> f = flags;
        f[1] = !f[1];
        Console.WriteLine(flags[1]);
        ReadOnlySpan<bool> constant = [true, false, true];
        ReadOnlySpan<double> d = [1.5, -0.0, double.NaN];
        ReadOnlySpan<long> l = [long.MaxValue, -1];
        ReadOnlySpan<char> c = ['x', '\n', '€'];
        Console.WriteLine($"{constant[2]} {constant[1]} {d[0] == 1.5} {d[2] == d[2]} {l[0]} {l[1]} {(int)c[2]}");

        Span<int> rest = buffer.Used();
        int groups = 0;
        while (rest.Length > 2)
        {
            Spans.Split(rest, 2, out var head, out rest);
            head[0] = head[1];
            groups += head.Length;
        }

        Console.WriteLine(groups);
        Spans.Split(rest, rest.Length, out _, out var none);
        Console.WriteLine(none.IsEmpty);
        Spans.Split(none, 0, out var x1, out var x2);
        Console.WriteLine(x1.Length + x2.Length);
        Console.WriteLine(Find(buffer.Shown(), 9));
        Console.WriteLine(Find(default, 9));
        Console.WriteLine(Find(Span<int>.Empty, 9));
        string[] words = { "a", "b", "c" };
        Span<string> w = words;
        w[0] = w[1] + w[2];
        string filler = w[0];
        w.Slice(1).Fill(filler);
        string kept = w[2];
        words = new string[0];
        Console.WriteLine(kept + words.Length);
        return 0;
    }
}
