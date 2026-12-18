using System;

sealed class Node
{
    public readonly int Key;
    public int Count = 1;
    public Node? Left;
    public Node? Right;

    public Node(int key) { Key = key; }
}

sealed class Tree
{
    private Node? _root;

    public int Nodes { get; private set; }

    public void Add(int key)
    {
        ref Node? slot = ref _root;
        while (slot != null)
        {
            if (slot.Key == key)
            {
                slot.Count++;
                return;
            }

            if (key < slot.Key)
            {
                slot = ref slot.Left;
            }
            else
            {
                slot = ref slot.Right;
            }
        }

        slot = new Node(key);
        Nodes++;
    }

    public int CountOf(int key)
    {
        ref readonly Node? node = ref _root;
        while (node != null && node.Key != key)
        {
            if (key < node.Key)
            {
                node = ref node.Left;
            }
            else
            {
                node = ref node.Right;
            }
        }

        return node == null ? 0 : node.Count;
    }

    public void Remove(int key)
    {
        int removed = 0;
        _root = Remove(_root, key, ref removed);
        Nodes -= removed;
    }

    private static Node? Remove(Node? node, int key, ref int removed)
    {
        if (node == null)
        {
            return null;
        }

        if (key < node.Key)
        {
            node.Left = Remove(node.Left, key, ref removed);
            return node;
        }

        if (key > node.Key)
        {
            node.Right = Remove(node.Right, key, ref removed);
            return node;
        }

        removed++;
        var left = node.Left;
        var right = node.Right;
        return Join(left, right);
    }

    private static Node? Join(Node? left, Node? right)
    {
        if (left == null)
        {
            return right;
        }

        left.Right = Join(left.Right, right);
        return left;
    }

    public void Show() => Show(in _root);

    private static void Show(in Node? node)
    {
        if (node == null)
        {
            return;
        }

        Show(in node.Left);
        Console.Write(node.Key);
        Console.Write(' ');
        Show(in node.Right);
    }
}

static class Program
{
    static int Main()
    {
        var tree = new Tree();
        int key = 3;
        for (int i = 0; i < 14; i++)
        {
            key = (key * 10 + 3) % 19;
            tree.Add(key);
        }

        tree.Add(key);
        tree.Show();
        Console.WriteLine(tree.Nodes);
        Console.WriteLine(tree.CountOf(key));
        Console.WriteLine(tree.CountOf(100));
        for (int i = 0; i < 19; i += 2)
        {
            tree.Remove(i);
        }

        tree.Show();
        return tree.Nodes;
    }
}
