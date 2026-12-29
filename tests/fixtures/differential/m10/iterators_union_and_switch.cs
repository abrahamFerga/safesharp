using System;
using System.Collections.Generic;
using static H;

struct Tx
{
    public string? S;
}

union Th(int, Tx);
static class U
{
    public static IEnumerable<int> Sizes(int n)
    {
        for (int k = 0; k < n; k++)
        {
            Th t = k % 2 == 0 ? new Th(k) : new Th(new Tx { S = k == 1 ? null : "four" });
            yield return t switch
            {
                int i => i,
                Tx s => s.S?.Length ?? -5
            };
            if (t is Tx { S: { } q })
            {
                yield return q.Length * 10;
            }
        }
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
        foreach (int x in U.Sizes(4))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
