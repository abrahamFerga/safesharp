using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
}

sealed class It
{
    public Shared<Nd>? S;
    public void Deconstruct(out Shared<Nd>? s, out int k)
    {
        s = S;
        k = 1;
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
        var i = new It
        {
            S = new Shared<Nd>(new Nd())
        };
        W(i is ({ Value.V: 0 }, 1));
        Console.WriteLine();
    }
}
