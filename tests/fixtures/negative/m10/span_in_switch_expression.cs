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
        int[] a = [1, 2];
        ReadOnlySpan<int> s = a;
        W(s switch
        {
            { Length: 2 } => 1,
            _ => 0
        });
        Console.WriteLine();
    }
}
