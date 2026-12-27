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
    static Result<int, Node> Half(int value) => value % 2 == 0 ? new Ok<int>(value / 2) : new Err<Node>(new Node(value));

    static Result<Node, Node> Choose(bool good) => good ? new Ok<Node>(new Node(1)) : new Err<Node>(new Node(2));

    static int Use(Node node) => node.Value;

    static void Main()
    {
        // The value is a number, so Unwrap() only reads it.
        var half = Half(8);
        Console.WriteLine($"{half.Unwrap()} {half.Unwrap()} {half.IsOk}");
        Node error = Half(7).UnwrapErr();
        Console.WriteLine(error.Value);

        var other = Half(9);
        if (other.IsErr) { Console.WriteLine(Use(other.UnwrapErr())); }

        for (int i = 0; i < 2; i++)
        {
            var either = Choose(i == 0);
            switch (either)
            {
                case Ok<Node> ok: ok.Value.Raise(); break;
                case Err<Node> err: err.Error.Value += 10; break;
            }

            Console.WriteLine(either.IsOk ? $"ok {either.Unwrap().Value}" : $"err {either.UnwrapErr().Value}");
        }
    }
}
