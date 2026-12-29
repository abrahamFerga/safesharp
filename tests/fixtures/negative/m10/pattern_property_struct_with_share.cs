using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
}

struct La
{
    public Shared<Nd>? S;
    public int K;
}

sealed class It
{
    public La L;
    public La C => L;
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
        var i = new It
        {
            L = new La
            {
                K = 1,
                S = new Shared<Nd>(new Nd())
            }
        };
        W(i is { C: { K: 1 } });
        Console.WriteLine();
    }
}
