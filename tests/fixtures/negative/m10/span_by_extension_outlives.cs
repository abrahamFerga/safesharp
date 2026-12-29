using System;
using static H;

static class X
{
    public static Span<int> Mid(this int[] a) => a.AsSpan(1);
    public static int[] Mk() => [1, 2];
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
        Span<int> x;
        {
            x = X.Mk().Mid();
        }

        W(x.Length);
        Console.WriteLine();
    }
}
