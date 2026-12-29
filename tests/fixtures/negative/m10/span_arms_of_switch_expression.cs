using System;
using static H;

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
        int[] a = [1];
        ReadOnlySpan<int> s = a;
        ReadOnlySpan<int> r = P(1) switch
        {
            1 => s,
            _ => s.Slice(1)};
        W(r.Length);
        Console.WriteLine();
    }
}
