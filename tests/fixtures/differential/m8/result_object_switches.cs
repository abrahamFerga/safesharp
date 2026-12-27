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
    static Result<Node, string> Make(int value) => value < 0 ? new Err<string>("bad") : new Ok<Node>(new Node(value));

    static string Describe(in Result<Node, string> result) => result switch
    {
        Ok<Node> ok => $"node {ok.Value.Value}",
        Err<string> err => $"error {err.Error}",
    };

    static int OrZero(in Option<Node> option) => option switch { Some<Node> some => some.Value.Value, _ => 0 };

    static void Raise(ref Result<Node, string> result)
    {
        switch (result)
        {
            case Ok<Node> ok:
                ok.Value.Raise();
                break;
            case Err<string>:
                result = new Err<string>("worse");
                break;
        }
    }

    static Node Take(Option<Node> option)
    {
        switch (option)
        {
            case Some<Node> some: return some.Value;
            default: return new Node(-1);
        }
    }

    static void Main()
    {
        for (int value = -1; value < 1; value++)
        {
            var result = Make(value);
            Console.WriteLine(Describe(in result));
            Raise(ref result);
            Console.WriteLine(Describe(in result));
        }

        Option<Node> some = new Some<Node>(new Node(5));
        Option<Node> none = new None();
        Console.WriteLine($"{OrZero(in some)} {OrZero(in none)} {Take(some).Value} {Take(none).Value}");
    }
}
