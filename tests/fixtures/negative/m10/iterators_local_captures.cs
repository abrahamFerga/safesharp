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
        int k = 2;
        IEnumerable<int> G()
        {
            yield return k;
        }

        foreach (int x in G())
        {
            W(x);
        }

        Console.WriteLine();
    }
}
