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
        static IEnumerable<int> Up(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return i;
            }
        }

        foreach (int i in Up(3))
        {
            W(i);
        }

        foreach (int i in Up(2))
        {
            foreach (int j in Up(i + 1))
            {
                W(i * 10 + j);
            }
        }

        Console.WriteLine();
    }
}
