using System;
using System.Collections.Generic;
using static H;

sealed class Node
{
    public int V;
    public Node? Next;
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
        static IEnumerable<T> Rep<T>(T v, int n)
            where T : unmanaged
        {
            for (int i = 0; i < n; i++)
            {
                yield return v;
            }
        }

        static IEnumerable<Node> Two()
        {
            yield return new Node
            {
                V = 1
            };
            yield return new Node
            {
                V = 2,
                Next = new Node
                {
                    V = 3
                }
            };
        }

        static IEnumerable<int> Map(IEnumerable<int> s, Func<int, int> f)
        {
            foreach (int x in s)
            {
                yield return f(x);
            }
        }

        foreach (double d in Rep(1.5, 2))
        {
            W(d > 1 ? 1 : 0);
        }

        foreach (var n in Two())
        {
            W(n is { Next: { V: var v } } ? v : n.V);
        }

        int k = 10;
        foreach (int x in Map(Rep(2, 2), v => v * k))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
