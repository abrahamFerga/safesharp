using System;
using System.Collections.Generic;
using static H;

static class U
{
    static readonly int Lim = 3;
    public static IEnumerable<string> G(int first)
    {
        yield return nameof(first);
        for (int i = 0; i < Lim; i++)
        {
            yield return $"{first + i:D3}";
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
        foreach (string s in U.G(5))
        {
            W(s);
        }

        Console.WriteLine();
    }
}
