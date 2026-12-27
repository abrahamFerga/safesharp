using System;
using System.Collections.Generic;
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

    static int Use(Node node) => node.Value;

    static Node? NodeOf(Result<Node, int> result)
    {
        switch (result)
        {
            case Ok<Node> ok:
                return ok.Value;
            case Err<int> err:
                Console.WriteLine($"error {err.Error}");
                return null;
            default:
                return null;
        }
    }

    static Node Or(Result<Node, int> result, int other)
    {
        if (result is Ok<Node> ok) { return ok.Value; }
        return new Node(other);
    }

    // Test first, take inside: the result is complete where the condition is false.
    static int TakeLarge(Result<Node, int> result)
    {
        if (result is Ok<Node> ok && ok.Value.Value > 5)
        {
            if (result is Ok<Node> taken) { return Use(taken.Value) * 100; }
        }

        return result.IsOk ? 1 : 0;
    }

    static void Main()
    {
        var list = new List<Node>();
        for (int value = -1; value < 3; value++)
        {
            if (Make(value) is Ok<Node> ok) { list.Add(ok.Value); }
        }

        foreach (var item in list) { Console.Write($"{item.Value} "); }
        Console.WriteLine(list.Count);

        Node? found = NodeOf(Make(4));
        Console.WriteLine(found == null ? -1 : found.Value);
        found = NodeOf(Make(-4));
        Console.WriteLine(found == null ? -1 : found.Value);
        Console.WriteLine($"{Or(Make(6), 1).Value} {Or(Make(-6), 1).Value} {TakeLarge(Make(8))} {TakeLarge(Make(2))} {TakeLarge(Make(-2))}");

        var result = Make(3);
        if (result is not Ok<Node> three) { return; }
        Node chain = new Node(30, three.Value);
        Console.WriteLine(chain.Sum());

        // The variable of the pattern gets a new case, and the result is gone.
        var other = Make(3);
        if (other is Ok<Node> changed)
        {
            changed = new Ok<Node>(new Node(9));
            Console.WriteLine(changed.Value.Value);
        }
    }
}
