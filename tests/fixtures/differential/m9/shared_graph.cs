using System;
using System.Collections.Generic;
using SafeSharp;

// A graph as a program writes it: the edges are structs with a share of a node, in a collection of the node.
struct Target
{
    public Shared<Node>? Node;
}

struct Edge
{
    public Target From;
    public Target To;
    public int Weight;
}

sealed class Node
{
    public string Name = "";
    public List<Edge> Edges = new List<Edge>();
    public Edge[]? Copies;
    public Dictionary<int, Edge> ByWeight = new Dictionary<int, Edge>();
    public Edge Best;
}

static class Program
{
    const int Length = 5000;

    static int Main()
    {
        var end = new Shared<Node>(new Node { Name = "end" });
        var node = end;
        for (int i = 0; i < Length; i++)
        {
            var next = new Node { Name = $"node {i}" };
            var edge = new Edge { To = new Target { Node = node }, Weight = i };
            if (i % 4 == 0)
            {
                next.Edges.Add(edge);
                next.Edges.Add(new Edge { From = new Target { Node = end }, Weight = 1 });
            }
            else if (i % 4 == 1)
            {
                next.Copies = new Edge[] { edge, edge, default };
            }
            else if (i % 4 == 2)
            {
                next.ByWeight[i] = edge;
            }
            else
            {
                next.Best = edge;
            }

            node = new Shared<Node>(next);
        }

        Console.WriteLine(node.Value.Name);
        var before = node.Value.Best.To.Node;
        Console.WriteLine(before == null ? "none" : before.Value.Name);
        node = end;
        if (before != null && before.Value.ByWeight.TryGetValue(Length - 2, out var found))
        {
            before = found.To.Node;
        }

        Console.WriteLine(before == null ? "none" : before.Value.Name);
        before = null;
        Console.WriteLine(node.Value.Name);
        return 0;
    }
}
