using System;
using System.Collections.Generic;

// ?. and ??= on parts of objects, lent objects, extension methods, in loops and with nested uses.
sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
    public string? Name { get; set; }
    public List<Node> Children = [];

    public Node Last()
    {
        Next ??= new Node(Value + 1);
        return Next;
    }

    public void Rename(string name) => Next?.SetName(name);

    public void SetName(string name) => Name = name;

    public int Depth() => 1 + (Next?.Depth() ?? 0);

    public Node First() => Children[0];

    public int Add(int a, int b) => Value + a * 10 + b * 100;
}

static class Extensions
{
    public static int Twice(this Node node) => node.Value * 2;

    public static void Bump(this Node node) => node.Value++;

    public static string Shout(this string text) => text + "!";
}

static class Program
{
    static Node? Pick(int value) => value % 2 == 0 ? new Node(value) : null;

    static int ByReference(ref Node? node)
    {
        node ??= new Node(50);
        node?.Bump();
        return node?.Twice() ?? 0;
    }

    static int Shared(in Node? node) => node?.Next?.Value ?? node?.Value ?? -1;

    static string? NameOf(in Node? node) => node?.Name?.Shout();

    static void Main()
    {
        var node = new Node(1);
        Console.WriteLine(node.Last().Value);
        node.Last().Value = 9;
        Console.WriteLine(node.Last().Value);
        node.Rename("named");
        Console.WriteLine(node.Next?.Name ?? "?");
        Console.WriteLine(node.Depth());
        Console.WriteLine(node.Next?.Twice() ?? 0);
        node.Next?.Bump();
        Console.WriteLine(Shared(in node.Next) + Shared(in node.Next!.Next));
        Console.WriteLine(NameOf(in node.Next) ?? "null");
        Console.WriteLine(NameOf(in node.Next.Next) ?? "null");
        node.Children.Add(new Node(5));
        node.Children[0].Next = new Node(6);
        Console.WriteLine(node.Children[0].Next?.Value ?? 0);
        Console.WriteLine(node.First().Next?.Twice() ?? 0);
        node.First().Next?.Bump();
        Console.WriteLine(node.Next?.Add(node.Children[0].Next?.Value ?? 0, node.First().Next?.Next?.Value ?? 3) ?? 0);
        Node? none = null;
        Console.WriteLine(ByReference(ref none));
        Console.WriteLine(ByReference(ref none));
        for (int i = 0; i < 4; i++)
        {
            Console.Write((Pick(i)?.Twice() ?? -i) + " ");
            Pick(i)?.Bump();
            Node? last = Pick(i);
            last ??= new Node(100 + i);
            if (i == 2)
            {
                continue;
            }

            Console.Write(last.Value + " ");
        }

        Console.WriteLine();
        string? text = null;
        for (int i = 0; i < 3; i++)
        {
            text ??= "start" + i;
            text += i;
        }

        Console.WriteLine(text?.Shout() ?? "");
        var nodes = new Node?[3];
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[^(i + 1)] ??= new Node(i);
        }

        Console.WriteLine(nodes[0]?.Value ?? 7);
        Console.WriteLine(nodes[^1]?.Next?.Value ?? 7);
    }
}
