using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static int Add(int a, int b = 5, params int[] r) => a + b + r.Length;
    public static IEnumerable<int> G(int n, int step = 2)
    {
        yield return Add(n);
        yield return Add(b: n, a: step);
        yield return Add(1, 2, 3, 4);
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
        foreach (int x in U.G(1))
        {
            W(x);
        }

        foreach (int x in U.G(step: 7, n: 2))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
