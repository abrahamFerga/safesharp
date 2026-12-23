using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public List<Node> Children = new List<Node>();
    public Dictionary<int, Node> Named = new Dictionary<int, Node>();

    public Node(int value)
    {
        Value = value;
    }

    public Node Last()
    {
        if (Children.Count == 0)
        {
            return this;
        }

        return Children[Children.Count - 1].Last();
    }

    public int Sum()
    {
        int sum = Value;
        foreach (var child in Children)
        {
            sum += child.Sum();
        }

        foreach (var child in Named.Values)
        {
            sum += child.Sum();
        }

        return sum;
    }
}

static class Program
{
    static Node Build(int depth)
    {
        var node = new Node(depth);
        for (int i = 0; i < depth; i++)
        {
            node.Children.Add(Build(depth - 1));
        }

        node.Named[depth] = new Node(100);
        return node;
    }

    static int Main()
    {
        var root = Build(4);
        Console.WriteLine(root.Sum());
        root.Last().Children.Add(new Node(1000));
        root.Children[0].Children[1].Value += 10000;
        root.Children[1].Named[3].Value++;
        Console.WriteLine(root.Sum());
        root.Children[0].Children.RemoveAt(1);
        root.Children.RemoveRange(1, 2);
        Console.WriteLine(root.Sum());
        root = new Node(5);
        return root.Sum();
    }
}
