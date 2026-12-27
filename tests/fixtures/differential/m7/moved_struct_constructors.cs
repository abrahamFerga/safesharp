using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Data
{
    public Node? Node;
    public List<int>? Items;
    public string? Text;
    public int Number;

    // C# gives the other fields their default values.
    public Data(int number) { Number = number; }

    public Data(Node? node) { Node = node; if (Node == null) { Text = "none"; } }

    public Data(string text, bool full)
    {
        Text = text;
        if (!full) { return; }
        Node = new Node(text.Length);
        Items = new List<int> { 1, 2 };
        Node.Value += Items.Count;
        Items = null;
        Number = Node.Value;
    }

    public readonly string Show() => $"{(Node == null ? "-" : $"{Node.Value}")} {(Items == null ? "-" : $"{Items.Count}")} {Text ?? "-"} {Number}";
}

struct Holder
{
    public Data Data { get; init; }
    public Data Second;
    public int Last;

    // The struct that comes first is moved into a part, the second one stays as default.
    public Holder(Data data, int last) { Data = data; Last = last; }
}

static class Program
{
    static Node? MakeNode(int value) => value == 0 ? null : new Node(value);

    static int Main()
    {
        Console.WriteLine(new Data(5).Show());
        Console.WriteLine(new Data(MakeNode(7)).Show() + " " + new Data("text", true).Show() + " " + new Data("text", false).Show());
        Console.WriteLine(new Data().Show() + " " + default(Data).Show());

        var data = new Data(3) { Items = new List<int> { 4, 5, 6 }, Text = "made" };
        Console.WriteLine(data.Show());

        Data parts;
        parts.Node = new Node(1);
        parts.Items = data.Items;
        parts.Text = data.Text;
        parts.Number = data.Number;
        parts.Node.Value = 11;
        Console.WriteLine(parts.Show());
        data.Items = null;
        Console.WriteLine(data.Show());

        data = default;
        Console.WriteLine(data.Show());
        data.Node = new Node(9);
        data = new Data { Node = data.Node, Number = 10 };
        Console.WriteLine(data.Show());
        parts = data;
        Console.WriteLine(parts.Show());

        var holder = new Holder(parts, 4);
        Console.WriteLine($"{holder.Data.Show()} | {holder.Second.Show()} | {holder.Last}");
        holder.Second = new Data(8);
        holder = new Holder { Data = holder.Second, Second = new Data("x", true), Last = holder.Last + 1 };
        Console.WriteLine($"{holder.Data.Show()} | {holder.Second.Show()} | {holder.Last}");
        var empty = new Holder();
        Console.WriteLine($"{empty.Data.Show()} | {empty.Second.Show()} | {empty.Last}");
        return 0;
    }
}
