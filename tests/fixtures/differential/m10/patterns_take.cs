using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public string Name = "";
    public Node? Next;
}

sealed class Leaf
{
    public string Text = "";
}

struct Pair
{
    public Node? First;
    public int Second;
}

union Tree(Node, Leaf, int);

sealed class Holder
{
    public Tree Tree = 0;
    public Pair Pair;
}

static class Program
{
    static Node Make(int value) => new Node { Value = value, Name = "made " + value.ToString(), Next = new Node { Value = value + 1 } };

    // Takes the object out of its place.
    static Node? Cut(Node? node) => node is { Value: > 1, Next: not null } found ? found.Next : null;

    static Node OrNew(Node? node)
    {
        switch (node)
        {
            case { Value: 3 } three:
                return three;
            case null:
                return new Node { Value = 100 };
            case Node other:
                other.Value *= 2;
                return other;
        }
    }

    static int Sum(List<Node> nodes, int limit)
    {
        int sum = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            switch (nodes[i])
            {
                case { Value: < 0 }:
                    continue;
                case { Value: var value } when value > limit:
                    return sum;
                case { Next: { Value: var after } }:
                    sum += after;
                    break;
                case { Name.Length: 0 }:
                    sum += 1000;
                    break;
            }

            if (nodes[i] is { Name: "stop" })
            {
                break;
            }
        }

        return sum;
    }

    static string Look(in Holder holder) => holder switch
    {
        { Tree: Leaf { Text: "x" } } => "leaf x",
        { Tree: Leaf { Text: var text } } => "leaf " + text,
        { Tree: int number } when number > 2 => "many",
        { Tree: int } => "few",
        { Pair: { First: { Value: 5 }, Second: 6 } } => "pair",
        _ => "other",
    };

    static Node Taken(Tree tree)
    {
        if (tree is not Node { Value: > 3 } node)
        {
            return new Node { Name = "too small" };
        }

        return node;
    }

    static string NameOf<T>(T value, List<T> list) where T : unmanaged => list switch
    {
        { Count: 0 } => "empty",
        { Count: 1 or 2 } when list.Count == 2 => "two",
        _ => "some",
    };

    static void Main()
    {
        Console.WriteLine($"{Cut(Make(1)) is null} {Cut(Make(2))!.Value} {Cut(null) is null}");
        Console.WriteLine($"{OrNew(null).Value} {OrNew(Make(3)).Name} {OrNew(Make(4)).Value}");
        var nodes = new List<Node>();
        nodes.Add(Make(1));
        nodes.Add(new Node { Value = -1 });
        nodes.Add(new Node { Value = 2 });
        nodes.Add(Make(5));
        nodes.Add(new Node { Value = 2, Name = "stop" });
        nodes.Add(Make(6));
        Console.WriteLine(Sum(nodes, 10));
        var holder = new Holder();
        Console.WriteLine(Look(in holder));
        holder.Tree = 3;
        Console.WriteLine(Look(in holder));
        holder.Tree = new Leaf { Text = "x" };
        Console.WriteLine(Look(in holder));
        holder.Tree = new Leaf { Text = "y" };
        Console.WriteLine(Look(in holder));
        holder.Tree = new Node();
        Console.WriteLine(Look(in holder));
        holder.Pair = new Pair { First = Make(5), Second = 6 };
        Console.WriteLine(Look(in holder));
        Console.WriteLine($"{Taken(Make(3)).Name}, {Taken(Make(4)).Name}, {Taken(9).Name}");

        Node? current = Make(7);
        int steps = 0;
        while (current is { } found)
        {
            steps += found.Value;
            current = found.Next;
        }

        var numbers = new List<int>();
        Console.WriteLine($"{steps} {current is null} {NameOf(1, new List<int>())}");
        numbers.Add(1);
        numbers.Add(1);
        Console.WriteLine(NameOf(1, numbers));
    }
}
