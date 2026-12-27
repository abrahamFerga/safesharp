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
    static Result<Node, string> Make(int value)
    {
        if (value < 0) { return new Err<string>($"{value} is negative"); }
        return new Ok<Node>(new Node(value));
    }

    static Option<Node> Find(int value) => value == 0 ? new None() : new Some<Node>(new Node(value));

    static int Use(Node node) => node.Value;

    static int Take(Result<Node, string> result) => result.IsOk ? result.Unwrap().Value : result.UnwrapErr().Length;

    static int Early(int value)
    {
        var result = Make(value);
        if (result.IsErr) { return -1; }
        Node node = result.Unwrap();
        node.Raise();
        return node.Value;
    }

    // The object has a new owner on every way, or none.
    static Node Either(Result<Node, string> first, Option<Node> second)
    {
        if (first.IsOk) { return first.Unwrap(); }
        if (second.IsSome) { return second.Unwrap(); }
        return new Node(first.UnwrapErr().Length);
    }

    static void Main()
    {
        Node node = Make(7).Unwrap();
        node.Next = Make(8).Unwrap();
        Console.WriteLine(node.Sum());
        Console.WriteLine($"{Take(Make(5))} {Take(Make(-5))} {Early(3)} {Early(-3)}");
        Console.WriteLine(Use(Make(9).Unwrap()) + Use(Find(4).Unwrap()));

        var result = Make(1);
        bool isOne = result.IsOk && result.Unwrap().Value == 1;
        result = Make(-1);
        Console.WriteLine($"{isOne} {result.IsOk} {result.IsErr} {result.UnwrapErr()}");
        Console.WriteLine($"{Find(0).IsNone} {Find(0).IsSome} {Find(1).IsNone} {Find(1).IsSome}");
        Console.WriteLine($"{Either(Make(1), Find(2)).Value} {Either(Make(-1), Find(2)).Value} {Either(Make(-1), Find(0)).Value}");

        // Nobody wants these objects, or only a part of them.
        Make(10).Unwrap();
        _ = Make(11).Unwrap();
        Make(12).Unwrap().Raise();
        Make(13);
        Console.WriteLine(Make(14).Unwrap().Next == null);
    }
}
