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

    static bool TryMake(int value, out Result<Node, int> result)
    {
        result = Make(value);
        return result.IsOk;
    }

    static bool TryGet(Result<Node, int> result, out Ok<Node> ok)
    {
        if (result is Ok<Node> matched) { ok = matched; return true; }
        ok = new Ok<Node>(new Node(0));
        return false;
    }

    // Takes the object and leaves another result.
    static Node Exchange(ref Result<Node, int> result, int value)
    {
        Node node = result.Unwrap();
        result = Make(value);
        return node;
    }

    // Lends the object to the caller.
    static Node Content(ref Result<Node, int> result)
    {
        if (result is Ok<Node> ok) { return ok.Value; }
        result = Make(77);
        return Content(ref result);
    }

    static void Swap(ref Result<Node, int> a, ref Result<Node, int> b)
    {
        var old = a;
        a = b;
        b = old;
    }

    static int Look(in Result<Node, int> result) => result is Ok<Node> ok ? ok.Value.Value : -100;

    static void Main()
    {
        Console.WriteLine($"{TryMake(-2, out var result)} {result.UnwrapErr()}");
        if (TryMake(5, out result)) { Console.WriteLine(Exchange(ref result, 6).Value); }
        Content(ref result).Value = 60;
        Content(ref result).Raise();
        Console.WriteLine(Look(in result));

        var other = Make(-1);
        Content(ref other).Raise();
        Swap(ref result, ref other);
        Console.WriteLine($"{Look(in result)} {Look(in other)}");
        ref var reference = ref other;
        reference = Make(-8);
        Console.WriteLine($"{other.IsOk} {TryGet(result, out var ok)} {ok.Value.Value} {TryGet(other, out ok)} {ok.Value.Value}");
    }
}
