using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
}

struct Pair
{
    public Node? Left;
    public int Count;
    public Pair(int count) { Left = new Node(count); Count = count; }
}

static class Program
{
    static Result<Pair, string> Make(int count)
    {
        if (count < 0) { return new Err<string>($"error {count}"); }
        return new Ok<Pair>(new Pair(count));
    }

    static void Main()
    {
        Console.WriteLine(Make(2).Unwrap().Count);
        Pair pair = Make(-2).Unwrap();
        Console.WriteLine(pair.Count);
    }
}
