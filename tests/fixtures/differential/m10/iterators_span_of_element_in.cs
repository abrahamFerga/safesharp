using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int[]> G()
    {
        yield return[1, 2];
        yield return[3];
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
        foreach (var a in U.G())
        {
            ReadOnlySpan<int> s = a.Length > 1 ? a.AsSpan(1) : a.AsSpan();
            foreach (int x in s)
            {
                W(x);
            }

            W(a is [_, var b] ? b : a is [var c] ? c : 0);
        }

        Console.WriteLine();
    }
}
