using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
}

static class Program
{
    static void Main()
    {
        Option<Node> option = new None();
        Console.WriteLine("before");
        Node node = option.Unwrap();
        Console.WriteLine(node.Value);
    }
}
