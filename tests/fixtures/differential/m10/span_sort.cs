using System;

struct Ranked : IComparable<Ranked>
{
    public int Key;
    public int Id;

    public Ranked(int key, int id)
    {
        Key = key;
        Id = id;
    }

    public int CompareTo(Ranked other) => Key.CompareTo(other.Key);
}

readonly record struct Pair(int A, int B);

static class Program
{
    static void Show(ReadOnlySpan<int> s)
    {
        foreach (int x in s)
        {
            Console.Write($"{x} ");
        }

        Console.WriteLine();
    }

    static void SortAll<T>(Span<T> span, Comparison<T> comparison)
        where T : unmanaged => span.Sort(comparison);

    static int Descending(int x, int y) => y.CompareTo(x);

    static int Main()
    {
        int[] a = { 5, 3, 9, 1, 7, 2 };
        a.AsSpan(1, 4).Sort();
        Show(a);
        Span<int> s = a;
        s.Slice(0, 3).Sort((x, y) => y - x);
        Show(s);
        s.Sort(Descending);
        Show(s);
        s.Slice(2, 0).Sort();
        SortAll(s, (x, y) => x % 3 - y % 3);
        Show(a);

        // Not stable, so the order of equal elements shows whether the steps are those of .NET.
        for (int count = 0; count < 70; count += 23)
        {
            var many = new Ranked[count];
            for (int i = 0; i < count; i++)
            {
                many[i] = new Ranked(i * 7 % 5, i);
            }

            var again = many.AsSpan().ToArray();
            many.AsSpan().Sort();
            int calls = 0;
            again.AsSpan().Sort((x, y) =>
            {
                calls++;
                return y.Key - x.Key;
            });
            foreach (var item in many)
            {
                Console.Write($"{item.Id} ");
            }

            Console.WriteLine();
            foreach (var item in again)
            {
                Console.Write($"{item.Id} ");
            }

            Console.WriteLine(calls);
        }

        double[] d = { 2, double.NaN, 1, double.NaN, -1 };
        d.AsSpan().Sort();
        Console.WriteLine($"{(d[0] < 0 || d[0] >= 0 ? 0 : 1)}{(d[1] < 0 || d[1] >= 0 ? 0 : 1)} {(int)d[2]} {(int)d[4]}");

        (int, string?)[] t = { (2, "b"), (1, "z"), (2, null), (2, "a") };
        t.AsSpan().Sort();
        foreach (var (number, text) in t)
        {
            Console.Write($"{number}{text ?? "-"} ");
        }

        Console.WriteLine();
        int?[] n = { 3, null, 1 };
        n.AsSpan().Sort();
        Console.WriteLine($"{(n[0].HasValue ? 1 : 0)} {n[1]!.Value} {n[2]!.Value}");
        n.AsSpan().Sort((x, y) => (y ?? 2) - (x ?? 2));
        Console.WriteLine($"{n[0]!.Value} {(n[1].HasValue ? 1 : 0)} {n[2]!.Value}");
        string[] w = { "pear", "fig", "apple" };
        w.AsSpan().Sort();
        Console.WriteLine($"{w[0]} {w[1]} {w[2]}");
        w.AsSpan().Sort((x, y) => x.Length - y.Length);
        Console.WriteLine($"{w[0]} {w[1]} {w[2]}");
        string?[] o = { "b", null, "a" };
        o.AsSpan().Sort();
        Console.WriteLine($"{o[0] ?? "-"}{o[1] ?? "-"}{o[2] ?? "-"}");
        Pair[] p = { new(1, 2), new(0, 5) };
        p.AsSpan().Sort((x, y) => x.A - y.A);
        Console.WriteLine(p[0].B);
        return 0;
    }
}
