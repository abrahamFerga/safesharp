using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
    public Nd? N;
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        var s = new Shared<Nd>(new Nd { V = 1, N = new Nd() });
        var n = s?.Value;
        W(n?.V ?? 0);
        if (s is { Value: var m })
            W(m.V);
        if (s.Value is { } o)
        {
            o.V = 3;
        }

        if (s.Value.N is { } p)
        {
            p.V = 4;
        }

        Console.WriteLine();
    }
}
