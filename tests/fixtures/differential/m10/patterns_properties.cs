using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value { get; set; }
    public string Name = "";
    public Node? Next;
    public Point Place;
    public int Double => Value * 2;
}

struct Point
{
    public int X;
    public int Y;
    public readonly int Sum => X + Y;
}

static class Program
{
    static string Describe(in Node? node) => node switch
    {
        null => "nothing",
        { Value: 0, Next: null } => "zero at the end",
        { Next: { Value: > 5, Name: "big" } } => "before big",
        { Next.Next.Value: 1 } => "two before one",
        { Name.Length: > 4, Double: var twice } => $"long {twice}",
        { Place: { X: > 0, Sum: 5 } } => "sum",
        { Place.Y: not (0 or 1), Name: var name } => $"y {name}",
        { Next: not null } => "has next",
        _ => "other",
    };

    static int Last(Node node)
    {
        if (node is { Next: null, Value: var value })
        {
            return value;
        }

        return node.Next is { } next ? next.Value : -1;
    }

    static int Count(in Node node)
    {
        int count = 1;
        ref readonly Node? current = ref node.Next;
        while (current is { Value: >= 0 })
        {
            count++;
            current = ref current.Next;
        }

        return count;
    }

    static bool IsPair(in int[]? array) => array is [1, var second] && second > 1;

    static bool HasEnds(in int[] array) => array is [1, .., 3];

    static Node Make(int value)
    {
        Console.Write($"make {value} ");
        return new Node { Value = value };
    }

    static void Main()
    {
        Node? node = null;
        Console.WriteLine(Describe(in node));
        node = new Node();
        Console.WriteLine(Describe(in node));
        node.Next = new Node { Value = 6, Name = "big" };
        Console.WriteLine(Describe(in node));
        node.Next.Name = "small";
        Console.WriteLine(Describe(in node));
        node.Next.Next = new Node { Value = 1 };
        Console.WriteLine(Describe(in node));
        node.Next.Next.Value = 2;
        node.Name = "a name";
        node.Value = 21;
        Console.WriteLine(Describe(in node));
        node.Name = "n";
        node.Place = new Point { X = 2, Y = 3 };
        Console.WriteLine(Describe(in node));
        node.Place.X = 0;
        Console.WriteLine(Describe(in node));
        Console.WriteLine(Count(in node));
        if (node.Next is Node next && next.Next is { Value: 2 } last)
        {
            next.Value++;
            last.Value += 5;
        }

        Console.WriteLine($"{node.Next!.Value} {node.Next.Next!.Value}");
        if (node.Next is not { Value: 7 })
        {
            Console.WriteLine("not");
        }

        Console.WriteLine($"{Make(3) is { Value: 3 }} {Make(4) is { Value: 3 }}");
        Console.WriteLine($"{Last(new Node { Value = 9 })} {Last(new Node { Next = new Node { Value = 8 } })}");

        int[]? array = null;
        Console.WriteLine(IsPair(in array));
        array = new int[] { 1, 2 };
        Console.WriteLine($"{IsPair(in array)} {HasEnds(in array)}");
        array = new int[] { 1, 3 };
        Console.WriteLine($"{IsPair(in array)} {HasEnds(in array)}");
        array = new int[] { 1, 5, 6, 3 };
        Console.WriteLine($"{IsPair(in array)} {HasEnds(in array)} {array is []} {array is [_, 5, ..]} {array is [.., 6]}");

        var list = new List<int>();
        Console.WriteLine(list is { Count: 0 });
        list.Add(1);
        Console.WriteLine(list is { Count: 0 });
        var points = new Point[] { new Point { X = 1 }, new Point { Y = 1 } };
        for (int i = 0; i < points.Length; i++)
        {
            Console.WriteLine(points[i] switch { { X: 1 } => "x", { Y: 1 } => "y", _ => "none" });
        }
    }
}
