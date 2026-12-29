using System;
using System.Collections.Generic;

interface IShape
{
    int Side();

    void Grow(int by);

    int Area() => Side() * Side();

    int Twice() => Area() + Area();

    void GrowTwice(int by)
    {
        Grow(by);
        Grow(by);
    }

    static abstract int Corners();
}

sealed class Square(int side) : IShape
{
    public int Side() => side;

    public void Grow(int by) => side += by;

    public static int Corners() => 4;
}

sealed class Odd : IShape
{
    private int _side = 3;

    public int Side() => _side;

    public void Grow(int by) => _side -= by;

    public int Area() => _side;

    public static int Corners() => _corners;

    private const int _corners = 9;
}

sealed class Node(string name)
{
    public string Name { get; } = name;

    public Node? Next;
}

static class Extensions
{
    public static int Length(this Node node)
    {
        int length = 1;
        if (node.Next != null)
        {
            length += node.Next.Length();
        }

        return length;
    }

    public static void Append(this Node node, Node last)
    {
        if (node.Next == null)
        {
            node.Next = last;
        }
        else
        {
            node.Next.Append(last);
        }
    }

    public static void AddAll(this List<int> list, params int[] values)
    {
        foreach (int value in values)
        {
            list.Add(value);
        }
    }

    public static T Pass<T>(this T value) => value;
}

static class Program
{
    static int Use<T>(T shape) where T : IShape
    {
        shape.GrowTwice(2);
        return shape.Twice() * 100 + T.Corners();
    }

    static List<string> Names(bool more)
    {
        List<string> names = ["a", "b" + "c"];
        if (!more)
        {
            return names;
        }

        names.Add(names[^1][..1]);
        return names;
    }

    static void Main()
    {
        Console.WriteLine($"{Use(new Square(1))} {Use(new Odd())}");
        var node = new Node("x");
        node.Append(new Node("y"));
        node.Append(new Node("z"));
        Console.WriteLine($"{node.Length()} {node.Next?.Next?.Name ?? "none"} {node.Next?.Next?.Next?.Name ?? "none"}");
        var passed = node.Pass();
        Console.WriteLine(passed.Name.Pass());
        List<int> numbers = [];
        numbers.AddAll();
        numbers.AddAll(1);
        numbers.AddAll(2, 3);
        numbers.AddAll([4, 5]);
        numbers[^2] += 10;
        numbers[^1]++;
        Console.WriteLine($"{numbers.Count} {numbers[^2]} {numbers[^1]}");
        Console.WriteLine($"{Names(true)[^1]} {Names(false).Count}");
        Node?[] nodes = [new Node("p"), new Node("q") { Next = new Node("r") }];
        if (nodes[^1] is { Next: { Name: "r" } } found)
        {
            found.Append(new Node("s"));
        }

        Console.WriteLine(nodes[1]!.Length());
        for (int i = 0; i < 3; i++)
        {
            string text = i switch
            {
                0 when nodes.Length == 2 => "zero",
                1 => "one"[1..],
                _ => $"""{i} "raw" """,
            };
            Console.WriteLine(text);
        }
    }
}
