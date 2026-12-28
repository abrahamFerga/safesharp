using System;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

static class Program
{
    static Node Replace(ref Node node)
    {
        node = new Node(2);
        return new Node(3);
    }

    static void Main()
    {
        var node = new Node(1);
        node.Next ??= Replace(ref node);
        Console.WriteLine(node.Next?.Value ?? 0);
    }
}
