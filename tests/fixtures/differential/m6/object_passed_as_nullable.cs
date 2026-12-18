using System;

sealed class Node
{
    public int Value;
    public Node? Next;

    public Node(int value) { Value = value; }
}

sealed class Pair
{
    public readonly Node Left = new Node(10);
    public Node Right = new Node(20);
}

static class Program
{
    static int Sum(in Node? node) => node == null ? 0 : node.Value + Sum(in node.Next);

    static int Length(in int[]? items) => items == null ? 0 : items.Length;

    static int Take(Node? node) => node == null ? -1 : node.Value;

    static Node? Convert(Node node) => node;

    static int Main()
    {
        var node = new Node(1);
        node.Next = new Node(2);
        var pair = new Pair();
        Console.WriteLine(Sum(in node));
        Console.WriteLine(Sum(in pair.Left) + Sum(in pair.Right));
        Node? single = new Node(5);
        Console.WriteLine(Sum(in single));
        {
            ref readonly Node? shared = ref node;
            Console.WriteLine(shared == null ? 0 : shared.Value);
        }

        var items = new int[4];
        int[]? nothing = null;
        Console.WriteLine(Length(in items) + Length(in nothing));
        Console.WriteLine(Take(new Node(7)) + Take(null));
        Node? converted = Convert(node);
        pair.Right.Next = converted;
        return Sum(in pair.Right);
    }
}
