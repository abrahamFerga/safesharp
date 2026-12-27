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
    static void Main()
    {
        Result<Node, int> result = new Ok<Node>(new Node(3));
        if (result is Ok<Node> ok)
        {
            result = new Err<int>(1);
            ok.Value.Raise();
            Console.WriteLine($"{ok.Value.Value} {result.UnwrapErr()}");
        }

        var holder = new Holder(5);
        if (holder.Content is Ok<Node> old)
        {
            holder.Content = new Ok<Node>(new Node(old.Value.Value * 10));
            Console.WriteLine(old.Value.Value);
        }

        if (holder.Content is Ok<Node> next) { Console.WriteLine(next.Value.Value); }
    }
}
