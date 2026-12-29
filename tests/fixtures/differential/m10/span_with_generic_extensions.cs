using System;
using static H;

static class X
{
    public static int Cnt<T>(this ReadOnlySpan<T> s, Func<T, bool> f)
        where T : unmanaged
    {
        int n = 0;
        foreach (T x in s)
            if (f(x))
                n++;
        return n;
    }

    public static T? Fst<T>(ReadOnlySpan<T> s)
        where T : unmanaged => s.IsEmpty ? null : s[0];
}

readonly record struct Rc(int A, int? B);
static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        int[] a = [1, 5, 7];
        int lim = 3;
        W(((ReadOnlySpan<int>)a).Cnt(x => x > lim));
        W(X.Fst<int>(a) ?? -1);
        W(X.Fst<int>(default) ?? -1);
        Rc[] r = [new(1, null), new(2, 3)];
        W(X.Fst<Rc>(r)?.A ?? 0);
        foreach (var(x, y)in r.AsSpan())
            W(x + (y ?? 10));
        var r1 = r[1] with
        {
            A = 6
        };
        r.AsSpan()[0] = r1;
        W(r[0] is (6, 3));
        W(X.Fst<Rc>(r)is { A: 6, B: { } bb } ? bb : 0);
        Console.WriteLine();
    }
}
