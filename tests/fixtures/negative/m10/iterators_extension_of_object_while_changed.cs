using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> Vals(this Node n)
    {
        yield return n.V;
        yield return n.V;
    }
}

sealed class Node
{
    public int V;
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
        var n = new Node
        {
            V = 4
        };
        foreach (int x in n.Vals())
        {
            n.V++;
            W(x);
        }

        Console.WriteLine();
    }
}
