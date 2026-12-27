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

struct Pair
{
    public Node? Left;
    public int Count;
    public Pair(int count) { Left = new Node(count); Count = count; }
}

static class Program
{
    static Ok<Node> Make(int value) => new Ok<Node>(new Node(value, new Node(1)));
    static Some<Pair> MakePair(int count) => new Some<Pair>(new Pair(count));
    static Result<Node, int> Try(int value) => value < 0 ? new Err<int>(value) : Make(value);
    static int Use(Node node) => node.Sum();

    static void Main()
    {
        Console.WriteLine($"{Make(1).Value.Value} {Make(2).Value.Sum()} {Make(3).Value.Next!.Value} {Use(Make(4).Value)}");
        Console.WriteLine($"{MakePair(5).Value.Count} {MakePair(6).Value.Left!.Value} {new Ok<Node>(new Node(7)).Value.Value}");
        Make(8).Value.Raise();
        Node node = Make(9).Value;
        Pair pair = MakePair(10).Value;
        Console.WriteLine($"{node.Value} {pair.Left!.Value}");
        if (Try(11) is Ok<Node> ok) { ok.Value.Raise(); Console.WriteLine(ok.Value.Value); }
        Console.WriteLine(Try(12) is Ok<Node> twelve && twelve.Value.Value == 12 ? "yes" : "no");
        Console.WriteLine($"{Try(-13).IsOk} {Try(-14).UnwrapErr()} {Try(15) is Err<int>}");
        foreach (int number in new Ok<int[]>(new int[] { 1, 2, 3 }).Value) { Console.Write(number); }
        Console.WriteLine();
    }
}
