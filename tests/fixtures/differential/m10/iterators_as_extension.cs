using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> Twice(this int[] a)
    {
        foreach (int x in a)
        {
            yield return x * 2;
        }
    }

    public static IEnumerable<int> Where(this IEnumerable<int> s, Func<int, bool> f)
    {
        foreach (int x in s)
        {
            if (f(x))
            {
                yield return x;
            }
        }
    }

    public static int Sum(this IEnumerable<int> s)
    {
        int t = 0;
        foreach (int x in s)
        {
            t += x;
        }

        return t;
    }

    public static IEnumerable<int> Vals(this Node n)
    {
        yield return n.V;
        if (n.Next is { } x)
        {
            yield return x.V;
        }
    }
}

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
        int[] a = [1, 2, 3];
        foreach (int x in a.Twice())
        {
            W(x);
        }

        W(a.Twice().Sum());
        int lim = 3;
        foreach (int x in a.Twice().Where(v => v > lim))
        {
            W(x);
        }

        W(a.Where(v => v > 1).Sum());
        var n = new Node
        {
            V = 4,
            Next = new Node
            {
                V = 5
            }
        };
        foreach (int x in n.Vals())
        {
            W(x);
        }

        Console.WriteLine();
    }
}
