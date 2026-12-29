using System;
using static H;

sealed class Bag(int[] items)
{
    public ReadOnlySpan<int> All => items;

    public void Bad()
    {
        Span<int> s = items;
        items = [2];
        s[0] = 1;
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
        var b = new Bag([1, 2]);
        b.Bad();
        W(b.All.Length);
        Console.WriteLine();
    }
}
