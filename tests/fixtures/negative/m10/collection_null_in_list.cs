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
        List<Node> nodes = [null!];
        Console.WriteLine(nodes.Count);
    }
}
