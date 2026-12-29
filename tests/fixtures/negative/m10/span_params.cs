using System;
using static H;

static class X
{
    public static int F(params ReadOnlySpan<int> s) => s.Length;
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
        W(X.F(1, 2));
        Console.WriteLine();
    }
}
