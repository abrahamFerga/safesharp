using System;
using static H;

sealed class Nd
{
    public int V;
}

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
        Nd? a = P(1) == 1 ? null : new Nd();
        if (a is (null or { V: 1 }) and var m)
            W(m?.V ?? 0);
        Console.WriteLine();
    }
}
