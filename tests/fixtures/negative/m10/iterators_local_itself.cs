using System;
using System.Collections.Generic;
using static H;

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
        static IEnumerable<int> G(int n)
        {
            yield return n;
            if (n > 0)
            {
                foreach (int x in G(n - 1))
                {
                    yield return x;
                }
            }
        }

        foreach (int x in G(2))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
