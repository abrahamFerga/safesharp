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

    static int Two(int a, int b) => a * 10 + b;

    static void Main()
    {
        Console.WriteLine(Two(Make(1).Unwrap().Value, Make(2).Unwrap().Value));
        Console.WriteLine(Two(Make(-1).Unwrap().Value, Make(3).Unwrap().Value));
    }
}
