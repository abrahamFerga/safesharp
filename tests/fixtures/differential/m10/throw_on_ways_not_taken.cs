using System;
using System.Collections.Generic;
using System.Diagnostics;

sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static int Sign(int value) => value > 0 ? 1 : value < 0 ? -1 : throw new ArgumentException("zero", nameof2);

    const string nameof2 = "value";

    static string Name(int day) => day switch { 1 => 1, 2 => 2, _ => throw new ArgumentOutOfRangeException("day") } == 1 ? "Monday" : "Tuesday";

    static string Known(string? text) => text ?? throw new ArgumentNullException("text");

    static Node Take(Node? node) => node ?? throw new InvalidOperationException("there is no node");

    static ref readonly Node First(in Node node)
    {
        if (node.Value < 0)
        {
            throw new NotSupportedException();
        }

        return ref node;
    }

    static int Never() => throw new NotImplementedException();

    static void Unused(string text) => throw new Exception($"unused {text}");

    static int Find(List<Node> nodes, int value)
    {
        for (int i = 0; ; i++)
        {
            if (i == nodes.Count)
            {
                throw new KeyNotFoundException($"no {value} in {nodes.Count} nodes");
            }

            if (nodes[i].Value == value)
            {
                return i;
            }
        }
    }

    static int Main()
    {
        Console.WriteLine(Sign(-5) + Sign(7));
        Console.WriteLine(Name(2));
        Console.WriteLine(Known("known"));
        var node = Take(new Node { Value = 3, Next = new Node { Value = 4 } });
        Console.WriteLine(First(in node).Value);
        var nodes = new List<Node> { Take(node), new Node { Value = 9 } };
        Debug.Assert(nodes.Count == 1, "left out", "details");
        Debug.Assert(Find(nodes, 100) == 0);
        Debug.Assert(nodes.Count == 1, $"left out {Never()}");
        if (nodes.Count > 5)
        {
            Unused("text");
            return Never();
        }

        return Find(nodes, 9);
    }
}
