using System;
using System.Collections.Generic;
using static H;

static class U
{
    static string? Nm(int i) => i % 2 == 0 ? null : "n" + i;
    public static IEnumerable<string> A(int n)
    {
        static int Dbl(int v) => v * 2;
        for (int i = 0; i < n; i++)
        {
            string? s = Nm(i);
            yield return s ?? "none";
            yield return s != null && s.Length > 1 ? s : "short";
            if (s is { Length: var len } && len > 1)
            {
                yield return "L" + len;
            }

            yield return i switch
            {
                0 => "zero",
                > 2 and var b => "big" + b,
                _ => "mid"
            };
            W(Dbl(i));
        }
    }

    public static IEnumerable<int> B(List<(int, int? )> l)
    {
        foreach (var(a, b)in l)
        {
            yield return a;
            if (b is not { } v)
            {
                continue;
            }

            yield return v;
            switch (a, b)
            {
                case (1, _):
                    yield return 11;
                    break;
                case (var x, > 5):
                    yield return x * 100;
                    break;
                default:
                    yield break;
            }
        }
    }

    public static IEnumerable<int> C(int[]? a)
    {
        if (a is [var f, .., var g])
        {
            yield return f;
            yield return g;
        }
        else if (a is null)
        {
            yield return -1;
        }

        yield return a?.Length ?? 0;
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
        foreach (string s in U.A(4))
        {
            W(s);
        }

        foreach (int i in U.B([(1, null), (1, 3), (2, 9), (5, 1), (6, 6)]))
        {
            W(i);
        }

        foreach (int i in U.C([1, 2, 3]))
        {
            W(i);
        }

        foreach (int i in U.C(null))
        {
            W(i);
        }

        foreach (int i in U.C([]))
        {
            W(i);
        }

        Console.WriteLine();
    }
}
