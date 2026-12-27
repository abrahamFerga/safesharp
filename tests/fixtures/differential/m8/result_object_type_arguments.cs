using System;
using System.Collections.Generic;
using System.Text;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
}

static class Program
{
    static Result<int[], string> Squares(int count)
    {
        if (count < 0) { return new Err<string>("negative"); }
        var squares = new int[count];
        for (int i = 0; i < count; i++) { squares[i] = i * i; }
        return new Ok<int[]>(squares);
    }

    static Result<List<Node>, List<string>> Nodes(string text)
    {
        var nodes = new List<Node>();
        var errors = new List<string>();
        foreach (char c in text)
        {
            if (c is >= '0' and <= '9') { nodes.Add(new Node(c - '0')); }
            else { errors.Add($"'{c}'"); }
        }

        if (errors.Count > 0) { return new Err<List<string>>(errors); }
        return new Ok<List<Node>>(nodes);
    }

    static Option<Dictionary<string, Node>> Names(bool any)
    {
        if (!any) { return new None(); }
        var names = new Dictionary<string, Node>();
        names["one"] = new Node(1);
        names["two"] = new Node(2);
        return new Some<Dictionary<string, Node>>(names);
    }

    static Option<Node?[]> Row()
    {
        var row = new Node?[3];
        row[1] = new Node(4);
        return new Some<Node?[]>(row);
    }

    static void Main()
    {
        int[] squares = Squares(5).Unwrap();
        Console.WriteLine($"{squares[4]} {Squares(-1).UnwrapErr()}");
        if (Squares(3) is Ok<int[]> ok)
        {
            ok.Value[0] = 9;
            foreach (int square in ok.Value) { Console.Write($"{square} "); }
            Console.WriteLine(ok.Value.Length);
        }

        var nodes = Nodes("482");
        if (nodes is Ok<List<Node>> all)
        {
            all.Value[1].Raise();
            all.Value.Add(new Node(7));
        }

        foreach (var node in nodes.Unwrap()) { Console.Write($"{node.Value} "); }
        Console.WriteLine();
        foreach (string error in Nodes("4x8y").UnwrapErr()) { Console.Write($"{error} "); }
        Console.WriteLine();

        var names = Names(true);
        if (names is Some<Dictionary<string, Node>> some)
        {
            some.Value["two"].Raise();
            Console.WriteLine($"{some.Value["two"].Value} {some.Value.ContainsKey("three")}");
        }

        Console.WriteLine($"{names.Unwrap().Count} {Names(false).IsNone}");

        var row = Row().Unwrap();
        Console.WriteLine($"{row[0] == null} {(row[1] == null ? 0 : row[1]!.Value)}");

        Option<Box<Node>> box = new Some<Box<Node>>(new Box<Node>(new Node(5)));
        if (box is Some<Box<Node>> full) { full.Value.Value.Raise(); }
        Console.WriteLine(box.Unwrap().Value.Value);
        Option<Box<int>> number = new Some<Box<int>>(new Box<int>(6));
        Console.WriteLine(number.Unwrap().Value);

        Result<StringBuilder, int> text = new Ok<StringBuilder>(new StringBuilder("a"));
        if (text is Ok<StringBuilder> builder) { builder.Value.Append("bc"); }
        Console.WriteLine(text.Unwrap().ToString());
    }
}
