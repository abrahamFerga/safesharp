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
    public Result<Node, string> Content;
    public Holder(Result<Node, string> content) { Content = content; }
}

static class Program
{
    static Result<Node, string> Make(int value) => value < 0 ? new Err<string>($"e{value}") : new Ok<Node>(new Node(value, new Node(1)));

    static int Look(in Result<Node, string> result)
    {
        if (result is Ok<Node> ok) { return ok.Value.Sum(); }
        if (result is Err<string> err) { return -err.Error.Length; }
        return 0;
    }

    static bool IsLarge(in Result<Node, string> result) => result is Ok<Node> ok && ok.Value.Value > 3 && ok.Value.Next != null;

    static string Name(in Result<Node, string> result) => result switch { Ok<Node> => "ok", Err<string> => "err" };

    static int Not(in Result<Node, string> result)
    {
        if (result is not Ok<Node> ok) { return -1; }
        return ok.Value.Value;
    }

    static void Main()
    {
        for (int value = -1; value < 6; value += 2)
        {
            var result = Make(value);
            Console.WriteLine($"{Look(in result)} {IsLarge(in result)} {Name(in result)} {Not(in result)} {result is Ok<Node>} {result.IsErr}");
            if (result is Ok<Node> ok && ok.Value.Next != null) { Console.WriteLine(ok.Value.Next.Value + ok.Value.Value); }
            var holder = new Holder(result);
            Console.WriteLine($"{Look(in holder.Content)} {(holder.Content is Ok<Node> inside ? inside.Value.Value : 0)} {holder.Content.IsOk}");
        }
    }
}
