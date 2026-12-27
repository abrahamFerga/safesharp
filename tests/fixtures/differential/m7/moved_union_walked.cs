using System;

// A loop that takes each node out of the union and puts the next one in its place.
struct End { public int Code; public End(int code) { Code = code; } }

sealed class Node
{
    public int Value;
    public Chain Next;
    public Node(int value, Chain next) { Value = value; Next = next; }
}

sealed class Pair
{
    public int Value;
    public Node? Next;
    public Pair(int value, Node? next) { Value = value; Next = next; }
}

union Chain(Node, Pair, End);

static class Program
{
    static Chain Build(int count)
    {
        Chain chain = new End(9);
        for (int i = 1; i <= count; i++) { chain = new Node(i, chain); }
        return chain;
    }

    static int Consume(Chain chain)
    {
        int sum = 0;
        while (chain is Node node)
        {
            sum = sum * 10 + node.Value;
            chain = node.Next;
        }

        return chain is End end ? sum * 10 + end.Code : -1;
    }

    static int Mixed(Chain chain)
    {
        int sum = 0;
        while (true)
        {
            switch (chain)
            {
                case Node node:
                    if (node.Value == 0) { return sum; }
                    sum += node.Value;
                    chain = node.Next;
                    continue;
                case Pair pair:
                    sum += pair.Value * 100;
                    if (pair.Next == null) { chain = new End(1000); } else { chain = pair.Next; }
                    break;
                case End end:
                    return sum + end.Code;
            }
        }
    }

    // Only looks. Each step goes into the union of the node before.
    static int Length(in Chain chain) => chain is Node node ? 1 + Length(in node.Next) : 0;

    static Chain Reverse(Chain chain)
    {
        Chain done = new End(8);
        while (chain is Node node)
        {
            chain = node.Next;
            node.Next = done;
            done = node;
        }

        return done;
    }

    static void Append(ref Chain chain, int value)
    {
        if (chain is Node node) { Append(ref node.Next, value); }
        else { chain = new Node(value, new End(7)); }
    }

    static void Main()
    {
        var chain = Build(5);
        Console.WriteLine(Length(in chain));
        Append(ref chain, 6);
        Console.WriteLine(Length(in chain));
        chain = Reverse(chain);
        Console.WriteLine(Consume(chain));
        Console.WriteLine(Consume(Build(0)));
        Console.WriteLine(Mixed(new Pair(3, new Node(4, new Pair(5, null)))));
        Console.WriteLine(Mixed(new Node(1, new Node(0, new Node(2, new End(5))))));
    }
}
