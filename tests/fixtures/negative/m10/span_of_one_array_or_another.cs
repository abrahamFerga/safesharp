using System;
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
        int[]? a = null;
        int[] b = [1];
        Span<int> s = a ?? b;
        b[0] = 3;
        W(s[0]);
        Console.WriteLine();
    }
}
