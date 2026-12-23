using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

sealed class Node
{
    public int Value;
    public List<List<Node>> Groups = new List<List<Node>>();
    public Node?[]?[]? Grid;
    public Dictionary<int, Queue<Node?[]>> Slots = new Dictionary<int, Queue<Node?[]>>();

    public Node(int value)
    {
        Value = value;
    }
}

static class Program
{
    static int Sum(in Node node)
    {
        int sum = node.Value;
        foreach (var group in node.Groups)
        {
            foreach (var child in group)
            {
                sum += Sum(in child);
            }
        }

        if (node.Grid != null)
        {
            foreach (var row in node.Grid)
            {
                if (row != null)
                {
                    foreach (var child in row)
                    {
                        if (child != null)
                        {
                            sum += Sum(in child);
                        }
                    }
                }
            }
        }

        return sum;
    }

    static Node Create(int depth)
    {
        var node = new Node(depth);
        if (depth > 0)
        {
            node.Groups.Add(new List<Node> { Create(depth - 1), Create(depth - 1) });
            node.Groups.Add(new List<Node>());
            node.Grid = new Node?[]?[3];
            node.Grid[1] = new Node?[2];
            node.Grid[1]![0] = Create(depth - 1);
            var queue = new Queue<Node?[]>();
            queue.Enqueue(new Node?[2]);
            queue.Peek()[1] = Create(depth - 1);
            node.Slots.Add(depth, queue);
        }

        return node;
    }

    static int Main()
    {
        var root = Create(5);
        Console.WriteLine(Sum(in root));
        root.Groups[0][1].Groups[0].RemoveAt(0);
        Console.WriteLine(Sum(in root));
        root.Grid![1]![0] = null;
        Console.WriteLine(Sum(in root));
        Console.WriteLine(root.Slots[5].Peek()[1]!.Slots[4].Count);
        root.Slots[5].Dequeue();
        root.Grid = null;
        root.Groups.Clear();
        return Sum(in root);
    }
}
