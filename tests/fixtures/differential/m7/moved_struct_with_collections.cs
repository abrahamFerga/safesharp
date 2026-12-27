using System;
using System.Collections.Generic;
using System.Text;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Document
{
    public int[]? Numbers;
    public Node?[]? Nodes;
    public List<string>? Lines;
    public List<Node>? Owned;
    public Dictionary<string, int>? Index;
    public StringBuilder? Text;
    public string? Title;

    public void AddLine(string line)
    {
        if (Lines == null) { Lines = new List<string>(); }
        Lines.Add(line);
        if (Index == null) { Index = new Dictionary<string, int>(); }
        Index[line] = Lines.Count;
    }

    public readonly int CountOf(string line) => Index != null && Index.TryGetValue(line, out int n) ? n : -1;
}

static class Program
{
    static Document Make(string title, int size)
    {
        var document = new Document { Title = title, Numbers = new int[size], Nodes = new Node?[size] };
        for (int i = 0; i < size; i++)
        {
            document.Numbers![i] = i * i;
            if (i % 2 == 0) { document.Nodes![i] = new Node(i); }
            document.AddLine(title + i);
        }

        document.Owned = new List<Node> { new Node(size), new Node(-size) };
        document.Text = new StringBuilder();
        document.Text.Append(title).Append(size);
        return document;
    }

    static void Show(in Document document)
    {
        int sum = 0;
        if (document.Numbers != null) { foreach (int n in document.Numbers) { sum += n; } }
        if (document.Nodes != null)
        {
            for (int i = 0; i < document.Nodes.Length; i++) { sum += document.Nodes[i] == null ? 1000 : document.Nodes[i]!.Value; }
        }

        if (document.Owned != null) { foreach (var node in document.Owned) { sum += node.Value * 7; } }
        Console.Write($"{document.Title ?? "-"} {sum}");
        if (document.Lines != null) { foreach (var line in document.Lines) { Console.Write(" " + line); } }
        Console.WriteLine(document.Text == null ? "" : " " + document.Text.ToString());
    }

    static List<string>? LinesOf(Document document) => document.Lines;

    static int[]? NumbersOf(ref Document document)
    {
        var numbers = document.Numbers;
        document.Numbers = null;
        return numbers;
    }

    static int Main()
    {
        var a = Make("a", 3);
        Show(in a);
        string? title = a.Title;
        var b = a;
        a = Make("b", 2);
        Show(in a);
        b.AddLine("more");
        b.Numbers![1] = 100;
        b.Nodes![1] = new Node(200);
        b.Nodes[0] = null;
        b.Owned!.RemoveAt(0);
        b.Text!.Append('!');
        Show(in b);
        Console.WriteLine($"{b.CountOf("more")} {b.CountOf("a1")} {b.CountOf("none")} {a.CountOf("b1")}");

        var numbers = NumbersOf(ref b);
        Console.WriteLine($"{numbers!.Length} {b.Numbers == null}");
        Show(in b);
        var lines = LinesOf(b);
        lines!.Add(title ?? "none");
        Console.WriteLine($"{lines.Count} {lines[lines.Count - 1]}");

        // The list goes from one struct to the other.
        var c = new Document { Title = "c", Lines = lines, Owned = a.Owned };
        a.Owned = null;
        a.Lines!.Clear();
        Show(in a);
        Show(in c);
        c.Owned!.Add(new Node(1));
        c.Lines = null;
        Show(in c);

        // Strings are shared, so taking one leaves the struct whole.
        string kept = c.Title + a.Title;
        var d = c;
        Console.WriteLine(kept + d.Title);
        return 0;
    }
}
