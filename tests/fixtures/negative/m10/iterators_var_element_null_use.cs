using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<Node?> G()
    {
        yield return null;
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
        foreach (var e in U.G())
        {
            if (e is var n)
            {
                W(n.V);
            }
        }

        Console.WriteLine();
    }
}
