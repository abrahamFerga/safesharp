using System;
using System.Collections.Generic;
using static H;

static class H
{
    public static int P(int v)
    {
        Console.Write("P" + v + " ");
        return v;
    }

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
        List<int> l = [1, 2];
        int[] a = [l[0], 2, 3];
        ReadOnlySpan<int> s = a;
        W(s.Length);
        List<string> n = ["a", "b"];
        W(n[^1]);
        ReadOnlySpan<string> t = ["x", "y" + P(1)];
        W(t[1]);
        W(t.Length);
        foreach (var(i, j)in (ReadOnlySpan<(int, int)>)[(1, 2), (3, 4)])
            W(i + j);
        Console.WriteLine();
    }
}
