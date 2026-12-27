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
        Result<Node, Node> result = new Ok<Node>(new Node(3));
        Console.WriteLine(result.IsErr);
        Node error = result.UnwrapErr();
        Console.WriteLine(error.Value);
    }
}
