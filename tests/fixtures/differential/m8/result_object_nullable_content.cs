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
    // Null is no error: there is just no such node.
    static Result<Node?, string> Find(int value)
    {
        if (value < 0) { return new Err<string>("negative"); }
        if (value == 0) { return new Ok<Node?>(null); }
        return new Ok<Node?>(new Node(value));
    }

    static void Main()
    {
        for (int value = -1; value < 2; value++)
        {
            var result = Find(value);
            if (result is Ok<Node?> ok)
            {
                if (ok.Value != null) { ok.Value.Raise(); }
                Console.WriteLine(ok.Value == null ? "nothing" : $"{ok.Value.Value}");
            }
            else
            {
                Console.WriteLine(result.UnwrapErr());
            }
        }

        Node? none = Find(0).Unwrap();
        Node? five = Find(5).Unwrap();
        Console.WriteLine($"{none == null} {(five == null ? 0 : five.Value)}");

        Option<Node?> option = new Some<Node?>(null);
        Console.WriteLine($"{option.IsSome} {option.Unwrap() == null}");
        Option<int[]?> numbers = new Some<int[]?>(new int[] { 1, 2 });
        Console.WriteLine(numbers.Unwrap()!.Length);
    }
}
