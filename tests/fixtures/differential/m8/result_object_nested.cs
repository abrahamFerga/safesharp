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
    static Result<Node, int> Make(int value) => value < 0 ? new Err<int>(value) : new Ok<Node>(new Node(value));

    static Result<Result<Node, int>, string> Outer(int value)
    {
        if (value == 0) { return new Err<string>("outer"); }
        return new Ok<Result<Node, int>>(Make(value));
    }

    static Option<Option<Node>> Twice(int value)
    {
        if (value == 0) { return new None(); }
        Option<Node> inner = new None();
        if (value > 1) { inner = new Some<Node>(new Node(value)); }
        return new Some<Option<Node>>(inner);
    }

    static void Main()
    {
        for (int value = -1; value < 2; value++)
        {
            var result = Outer(value);
            if (result is Ok<Result<Node, int>> ok)
            {
                if (ok.Value is Ok<Node> node) { node.Value.Raise(); Console.WriteLine($"node {node.Value.Value}"); }
                else { Console.WriteLine($"error {ok.Value.UnwrapErr()}"); }
            }
            else { Console.WriteLine(result.UnwrapErr()); }
        }

        Console.WriteLine(Outer(6).Unwrap().Unwrap().Value);
        Console.WriteLine($"{Twice(0).IsSome} {Twice(1).Unwrap().IsSome} {Twice(2).Unwrap().IsSome} {Twice(3).Unwrap().Unwrap().Value}");

        Option<Result<Node, int>> option = new Some<Result<Node, int>>(Make(-9));
        if (option is Some<Result<Node, int>> some && some.Value.IsErr) { Console.WriteLine(some.Value.UnwrapErr()); }
        Option<Option<int>> numbers = new Some<Option<int>>(new Some<int>(4));
        Console.WriteLine($"{numbers.Unwrap().Unwrap()} {numbers.IsSome}");
    }
}
