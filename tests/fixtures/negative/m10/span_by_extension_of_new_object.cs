using System;
using static H;

sealed class Bag
{
    public int[] It = [1];
}

static class X
{
    public static ReadOnlySpan<int> Rd(this Bag b) => b.It;
    public static ReadOnlySpan<int> Q() => new Bag().Rd();
}

static class H
{
    public static string Q(string s)
    {
        Console.Write("Q" + s + " ");
        return s;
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
        W(X.Q()[0]);
        ReadOnlySpan<int> s = default;
        {
            s = new Bag().Rd();
        }

        W(s.Length);
        Console.WriteLine();
    }
}
