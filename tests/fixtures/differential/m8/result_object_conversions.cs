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
    public Result<Node, int> Content = new Err<int>(1);
}

static class Program
{
    static Result<Node, int> ByReturn(Node node) => new Ok<Node>(node);
    static Result<Node, int> ByCreation(Node node) => new Result<Node, int>(new Ok<Node>(node));
    static Result<Node, int> ByCast(Node node) => (Result<Node, int>)new Ok<Node>(node);

    static Result<Node, int> ByVariable(Node node)
    {
        var ok = new Ok<Node>(node);
        return ok;
    }

    static Result<Node, int> ByShortCreation(Node node)
    {
        Result<Node, int> result = new(new Ok<Node>(node));
        return result;
    }

    static Result<Node, int> ByCondition(bool good, Node node) => good ? new Ok<Node>(node) : new Err<int>(node.Value);

    static int Look(in Result<Node, int> result) => result is Ok<Node> ok ? ok.Value.Value : -1;

    static int Take(Result<Node, int> result) => Look(in result);

    static void Main()
    {
        Console.WriteLine($"{Take(ByReturn(new Node(1)))} {Take(ByCreation(new Node(2)))} {Take(ByCast(new Node(3)))}");
        Console.WriteLine($"{Take(ByVariable(new Node(4)))} {Take(ByShortCreation(new Node(5)))}");
        Console.WriteLine($"{Take(ByCondition(true, new Node(6)))} {ByCondition(false, new Node(7)).UnwrapErr()}");
        Console.WriteLine($"{Take(new Ok<Node>(new Node(8)))} {Take(new Err<int>(3))}");

        var holder = new Holder { Content = new Ok<Node>(new Node(9)) };
        Console.WriteLine(Look(in holder.Content));
        holder.Content = new Err<int>(4);
        Console.WriteLine(holder.Content.UnwrapErr());

        Result<Node, int> result;
        if (holder.Content.IsOk) { result = new Err<int>(5); }
        else { result = new Ok<Node>(new Node(10)); }
        var moved = result;
        result = new Ok<Node>(new Node(11));
        Console.WriteLine($"{Take(moved)} {Look(in result)}");
        Option<Node> none = new(new None());
        Console.WriteLine(none.IsSome);
    }
}
