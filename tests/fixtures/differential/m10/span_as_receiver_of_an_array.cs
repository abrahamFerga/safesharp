using System;
using static H;

static class X
{
    public static int Sum(this ReadOnlySpan<int> s)
    {
        int t = 0;
        foreach (int x in s)
            t += x;
        return t;
    }

    public static void Neg(this Span<int> s)
    {
        foreach (ref int x in s)
            x = -x;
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
        int[] a = [1, 2];
        W(a.Sum());
        a.Neg();
        W(a[0]);
        Console.WriteLine();
    }
}
