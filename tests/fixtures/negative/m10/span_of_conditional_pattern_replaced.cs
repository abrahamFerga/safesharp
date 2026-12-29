using System;
using static H;

sealed class C
{
    public int[]? A;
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
        var c = new C
        {
            A = [1]
        };
        ReadOnlySpan<int> s = c.A is { } o ? o : default;
        c.A = null;
        W(s.Length);
        Console.WriteLine();
    }
}
