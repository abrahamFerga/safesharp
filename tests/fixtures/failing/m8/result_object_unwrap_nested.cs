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

    static Result<Result<Node, int>, string> Outer(int value) => new Ok<Result<Node, int>>(Make(value));

    static void Main()
    {
        Console.WriteLine(Outer(1).Unwrap().Unwrap().Value);
        Console.WriteLine(Outer(-1).Unwrap().Unwrap().Value);
    }
}
