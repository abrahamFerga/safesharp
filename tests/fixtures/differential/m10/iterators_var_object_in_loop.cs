using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<Node?> Holes(List<Node> l)
    {
        yield return null;
        foreach (var n in l)
        {
            yield return n;
        }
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
        List<Node> l = [new Node
        {
            V = 5
        }

        ];
        foreach (var n in U.Holes(l))
        {
            if (n is var m && m != null)
            {
                W(m.V);
            }

            if (n is { } k)
            {
                W(k.V + 1);
            }

            W(n is var j ? j?.V ?? -1 : 0);
        }

        Console.WriteLine();
    }
}
