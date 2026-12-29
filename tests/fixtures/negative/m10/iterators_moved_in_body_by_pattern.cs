using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G()
    {
        yield return 1;
    }

    public static void Eat(Node n)
    {
        P(n.V);
    }

    static void P(int v) => Console.Write(v);
}

sealed class Node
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
}

static class Program
{
    static void Main()
    {
        var n = new Node
        {
            V = 1
        };
        foreach (int x in U.G())
        {
            if (x is> 0 and var y)
            {
                U.Eat(n);
            }
        }

        Console.WriteLine();
    }
}
