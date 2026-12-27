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

sealed class Holder
{
    public Result<Node, int> Content;
    public Holder(int value) { Content = new Ok<Node>(new Node(value)); }
}

static class Program
{
    static Result<Node, int> Make(int value)
    {
        Console.Write($"make {value}, ");
        return value < 0 ? new Err<int>(value) : new Ok<Node>(new Node(value));
    }

    static int Log(int value)
    {
        Console.Write($"log {value}, ");
        return value;
    }

    static int Three(int a, int b, int c) => a * 100 + b * 10 + c;

    static int Clear(ref Result<Node, int> result)
    {
        result = new Err<int>(Log(8));
        return 9;
    }

    static void Main()
    {
        Console.WriteLine(Three(Log(1), Make(2).Unwrap().Value, Log(3)));
        Console.WriteLine(Make(4).Unwrap().Value + Log(5) * Make(-6).UnwrapErr());
        Make(1).Unwrap().Value = Make(Log(2)).Unwrap().Value;
        Console.WriteLine();

        // The field is empty after the first argument, and has a result again before the next read.
        var holder = new Holder(7);
        Console.WriteLine(Three(holder.Content.Unwrap().Value, Log(8), 9));
        holder.Content = Make(-7);
        Console.WriteLine(holder.Content.UnwrapErr());

        // The old number is read before the result is replaced.
        var result = Make(3);
        Console.WriteLine((result is Ok<Node> ok ? ok.Value.Value : 0) + Clear(ref result));
        Console.WriteLine(new Node(Log(1), Make(2).Unwrap()).Sum());
        var second = Log(1) == 1 ? Make(4) : Make(5);
        Console.WriteLine(second.Unwrap().Value);
    }
}
