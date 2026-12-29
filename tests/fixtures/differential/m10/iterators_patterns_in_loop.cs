using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> Three(int s)
    {
        yield return s;
        if (s > 1)
        {
            yield return s * 2;
        }

        yield return -s;
    }

    public static IEnumerable<string?> Words()
    {
        yield return "ab";
        yield return null;
        yield return "x";
    }

    public static IEnumerable<int?> Maybe()
    {
        yield return 1;
        yield return null;
        yield return 7;
    }

    public static IEnumerable<(int A, string? B)> Pairs()
    {
        yield return (1, "one");
        yield return (2, null);
        yield return (3, "three");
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
        foreach (int x in U.Three(4))
        {
            if (x is> 0 and var p)
            {
                W(p);
            }
            else if (x is < 0 and var q)
            {
                W(q * 10);
            }

            W(x switch
            {
                > 5 and var b => b + 1,
                var c => c - 1
            });
        }

        foreach (string? w in U.Words())
        {
            W(w?.Length ?? -1);
            W(w ?? "null");
            if (w is ['a', .., var r])
            {
                W(r == 'b' ? 1 : 0);
            }

            string t = w switch
            {
                "ab" => "AB",
                { Length: 1 } one => one + "!",
                var o => o ?? "none"
            };
            W(t);
        }

        foreach (int? m in U.Maybe())
        {
            if (m is { } v)
            {
                W(v);
            }

            if (m is int n and > 3)
            {
                W(n);
            }

            W(m ?? 9);
            switch (m)
            {
                case null:
                    W("n");
                    break;
                case 1:
                    W("1");
                    break;
                case var z when z > 5:
                    W(z ?? 0);
                    continue;
            }

            W("e");
        }

        foreach (var(a, b)in U.Pairs())
        {
            W(a);
            W(b ?? "-");
        }

        foreach (var pr in U.Pairs())
        {
            if (pr is (> 1, { } s))
            {
                W(s);
            }

            W(pr is (_, null) ? 1 : 0);
        }

        Console.WriteLine();
    }
}
