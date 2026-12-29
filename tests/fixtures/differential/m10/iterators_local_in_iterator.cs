using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(int n)
    {
        static IEnumerable<int> In(int m)
        {
            yield return m;
            if (m > 1)
            {
                yield break;
            }

            yield return -m;
        }

        for (int i = 0; i < n; i++)
        {
            foreach (int x in In(i))
            {
                yield return x;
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
        foreach (int x in U.G(3))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
