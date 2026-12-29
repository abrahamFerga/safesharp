using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<Node> Made(int n)
    {
        for (int i = 0; i < n; i++)
        {
            yield return new Node
            {
                V = i,
                S = i % 2 == 0 ? null : "s" + i,
                Next = i > 1 ? new Node
                {
                    V = i * 10
                }

                : null
            };
        }
    }

    public static IEnumerable<Node?> Holes(List<Node> l)
    {
        yield return null;
        foreach (var n in l)
        {
            yield return n;
            yield return null;
        }
    }
}

sealed class Node
{
    public int V;
    public string? S;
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
        foreach (var n in U.Made(4))
        {
            W(n.S?.Length ?? n.V);
            if (n is { Next: { V: > 20 and var big } })
            {
                W(big);
            }

            if (n.Next is { } x)
            {
                W(x.V);
            }

            W(n switch
            {
                { S: null, V: var v } => v,
                { S: "s1" } => 100,
                _ => 200
            });
        }

        List<Node> l = [new Node
        {
            V = 5
        }, new Node
        {
            V = 6,
            S = "six"
        }

        ];
        foreach (var n in U.Holes(l))
        {
            W(n?.V ?? -1);
            W(n?.S ?? "no");
            if (n is null)
            {
                continue;
            }

            W(n.V);
        }

        foreach (Node? n in U.Holes(l))
        {
            if (n is { S: { } s } && s.Length > 2)
            {
                W(s);
                break;
            }
        }

        W(l.Count);
        Console.WriteLine();
    }
}
