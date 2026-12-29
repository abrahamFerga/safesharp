using System;
using static H;

sealed class D(string n) : IDisposable
{
    public int V = 1;
    public void Dispose() => W("d" + n);
}

static class U
{
    public static int Do(Func<int, int> f) => f(1) + f(2);
}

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
        using (var d = new D("a"))
        {
            W(U.Do(x => x + d.V));
            U.Do(x => d.V += x);
            var(p, q) = (d.V, 2);
            W(p + q);
            if (p > 0)
                goto o;
            W("no");
        }

        o:
            W("o");
        for (int i = 0; i < 3; i++)
        {
            using var e = new D("l" + i);
            if (i == 1)
                goto n;
            W(e?.V ?? 0);
            n:
                ;
        }

        W(U.Do(x =>
        {
            using var z = new D("z" + x);
            return z.V;
        }));
        Console.WriteLine();
    }
}
