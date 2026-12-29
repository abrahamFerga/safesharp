using System;
using static H;

sealed class C
{
    public int[] A = [1];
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
        C? c = new C();
        ReadOnlySpan<int> s = c?.A;
        c = null;
        W(s.Length);
        Console.WriteLine();
    }
}
