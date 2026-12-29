using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<((int A, int? B) P, string? S)> G()
    {
        yield return ((1, null), "a");
        yield return ((2, 3), null);
    }
}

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
        foreach (var((a, b), s)in U.G())
        {
            W(a);
            W(b ?? 0);
            W(s ?? "-");
        }

        foreach (var((a, _), _)in U.G())
        {
            W(a);
        }

        Console.WriteLine();
    }
}
