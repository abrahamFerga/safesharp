using System;
using static H;

sealed class Bag
{
    public int[] It = [1, 2, 3];
    public string T = "txt";
    public Bag? Nx;
}

static class X
{
    public static Span<int> All(this Bag b) => b.It;
    public static ReadOnlySpan<int> Rd(this Bag b) => b.It.AsSpan(1);
    public static ReadOnlySpan<char> Tx(this Bag b) => b.T;
    public static int Tot(this Bag b)
    {
        int s = 0;
        foreach (int x in b.All())
            s += x;
        return s;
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
        b.All()[0] = 9;
        W(b.Rd()[1]);
        W(b.Tx().Length);
        W(b.Tot());
        b.Nx = new Bag();
        W(b.Nx?.Rd().Length ?? 0);
        W(b.Nx.Tot());
        if (b.Nx is { } n)
        {
            n.All()[2] = 7;
            W(n.Rd()[1]);
        }

        W(b.Nx.Tot());
        Console.WriteLine();
    }
}
