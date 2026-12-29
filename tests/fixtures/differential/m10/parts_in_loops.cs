using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static int Sum(params (int A, int B)[] v)
    {
        int s = 0;
        foreach (var(a, b)in v)
            s += a * b;
        return s;
    }

    public static string T(params (string, int? )[] v)
    {
        string r = "";
        foreach (var(n, k)in v)
            r += n + (k ?? -1);
        return r;
    }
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
        W(U.Sum((1, 2), (3, 4)));
        W(U.Sum());
        W(U.T(("a", 1), ("b", null)));
        foreach (var(a, b)in (List<(int, int)>)[(1, 2), (3, 4)])
        {
            W(a + b);
        }

        List<(int A, string? B)> l = [(1, "x"), (2, null)];
        foreach (var(a, b)in l)
        {
            W(a);
            W(b);
        }

        (int, int)[] r = [(5, 6), (7, 8)];
        foreach ((int a, int b)in r)
            W(a - b);
        W(r[^1].Item2);
        W(l[^1].A);
        List<int?> o = [1, null, 3];
        int n = 0;
        foreach (int? v in o)
            n += v ?? 10;
        W(n);
        W(o[^2] is null);
        o[^2] ??= 5;
        W(o[1] ?? 0);
        int? [] e = [null, 2];
        W(e[^1] == 2);
        W(e is [null, 2]);
        W(e is [_, > 2]);
        W(r is [(5, _), ..]);
        W(r is [.., (7, var z)] && z == 8);
        Console.WriteLine();
    }
}
