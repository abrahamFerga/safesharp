using System;
using System.Diagnostics.Contracts;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

static class Program
{
    static void Take(Node node) => node.Value++;


    static void Main()
    {
        Node? node = new Node(1);
        Take(node);
        Console.WriteLine(node?.Value ?? 0);
    }
}
