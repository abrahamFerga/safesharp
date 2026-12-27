using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

static class Program
{
    static Result<Node, string> Make(int value) => value < 0 ? new Err<string>($"{value} is negative") : new Ok<Node>(new Node(value));

    static int LengthOf(in Result<Node, string> result) => result.IsErr ? result.UnwrapErr().Length : 0;

    static Result<int, string> Double(int value)
    {
        var result = Make(value);
        if (result.IsErr)
        {
            Console.WriteLine($"log: {result.UnwrapErr()}");
            return new Err<string>(result.UnwrapErr());
        }

        return new Ok<int>(result.Unwrap().Value * 2);
    }

    static void Main()
    {
        var result = Make(-3);
        Console.WriteLine($"{result.UnwrapErr()} {LengthOf(in result)} {result.UnwrapErr()} {result.IsErr}");
        string kept = result.UnwrapErr();
        result = Make(4);
        Console.WriteLine($"{kept} {LengthOf(in result)} {result.Unwrap().Value}");
        Console.WriteLine($"{Double(5).Unwrap()} {Double(-5).UnwrapErr()}");
    }
}
