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
    static Result<Node, int> Make(int value)
    {
        Console.Write($"make {value}, ");
        if (value < 0) { return new Err<int>(value); }
        return new Ok<Node>(new Node(value));
    }

    static void Main()
    {
        var result = Make(3);
        Console.WriteLine(result.UnwrapErr());
    }
}
