using System;
using System.Collections.Generic;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

static class Program
{
    static void Main()
    {
        var node = new Node(1);
        List<Node> nodes = [node];
        Console.WriteLine(node.Value + nodes.Count);
    }
}
