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

    static Option<Node> Next(Node node) => node.Value == 0 ? new None() : new Some<Node>(new Node(node.Value - 1, node));

    static void Main()
    {
        Node? list = null;
        for (int i = -2; i < 4; i++)
        {
            var result = Make(i);
            if (result.IsErr) { Console.Write($"{result.UnwrapErr()} "); continue; }
            if (i == 3) { break; }
            list = new Node(result.Unwrap().Value, list);
        }

        Console.WriteLine(list == null ? 0 : list.Sum());

        // The result is replaced while the old one was only looked at.
        var state = Make(3);
        int rounds = 0;
        while (state is Ok<Node> ok)
        {
            rounds++;
            state = Make(ok.Value.Value - 1);
        }

        Console.WriteLine($"{rounds} {state.UnwrapErr()}");

        // Each round takes the option and makes another.
        Option<Node> current = new Some<Node>(new Node(4));
        int length = 0;
        while (true)
        {
            Node node = current.Unwrap();
            current = Next(node);
            length++;
            if (current.IsNone) { break; }
        }

        Console.WriteLine(length);
    }
}
