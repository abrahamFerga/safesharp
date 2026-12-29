using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<Shared<Node>?> G(List<Shared<Node>> l)
    {
        foreach (var s in l)
        {
            yield return s;
            yield return null;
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
        List<Shared<Node>> l = [new Shared<Node>(new Node { V = 3 })];
        Shared<Node>? kept = null;
        foreach (var s in U.G(l))
        {
            kept ??= s;
            W(s?.Value.V ?? -1);
            if (s is { } p)
            {
                W(p.Value.V);
            }
        }

        W(kept?.Value.V ?? 0);
        Console.WriteLine();
    }
}
