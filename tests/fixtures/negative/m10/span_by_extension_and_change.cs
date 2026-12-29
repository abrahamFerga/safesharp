using System;
using static H;

sealed class Bag
{
    public int[] It = [1];
}

static class X
{
    public static ReadOnlySpan<int> Rd(this Bag b) => b.It;
    public static void Rep(this Bag b)
    {
        b.It = [2];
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
        var b = new Bag();
        var s = b.Rd();
        b.Rep();
        W(s[0]);
        Console.WriteLine();
    }
}
