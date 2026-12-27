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
    static Ok<Node> Make(int value) => new Ok<Node>(new Node(value));

    static Ok<Node> Raise(Ok<Node> ok)
    {
        ok.Value.Raise();
        return ok;
    }

    static Node Content(Ok<Node> ok) => ok.Value;

    static Node Lend(ref Ok<Node> ok) => ok.Value;

    static ref int Number(ref Ok<Node> ok) => ref ok.Value.Value;

    static int Look(in Ok<Node> ok) => ok.Value.Value;

    static void Renew(ref Ok<Node> ok)
    {
        Node old = ok.Value;
        ok = new Ok<Node>(new Node(old.Value + 1));
    }

    static bool TryMake(int value, out Ok<Node> ok)
    {
        ok = Make(value);
        return value > 0;
    }

    static void Main()
    {
        Console.WriteLine(Content(Raise(Make(1))).Value);
        var ok = Make(4);
        Lend(ref ok).Raise();
        Number(ref ok) += 10;
        Console.WriteLine(Look(in ok));
        Renew(ref ok);
        Console.WriteLine(Look(in ok));

        // Taken out, changed and put back.
        Node node = ok.Value;
        node.Raise();
        ok = new Ok<Node>(node);
        Console.WriteLine(ok.Value.Value);
        Console.WriteLine($"{TryMake(3, out var made)} {made.Value.Value}");

        Ok<Node> later;
        if (made.Value.Value == 3) { later = made; } else { later = Make(0); }
        Result<Node, int> result = later;
        Console.WriteLine(result.IsOk);
        var err = new Err<Node>(new Node(6));
        err.Error.Raise();
        var some = new Some<Node>(err.Error);
        Console.WriteLine(some.Value.Value);
    }
}
