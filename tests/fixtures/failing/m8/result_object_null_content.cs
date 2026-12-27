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
        Result<Node?, int> result = new Ok<Node?>(null);
        Console.WriteLine(result.IsOk);
        Console.WriteLine(result.Unwrap()!.Value);
    }
}
