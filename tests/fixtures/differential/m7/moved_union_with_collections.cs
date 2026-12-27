using System;
using System.Collections.Generic;

// Arrays and collections are in a struct or class of the union. Objects go between unions, collections and arrays.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Many { public List<Node>? Nodes; public int[]? Numbers; public string? Name; }

sealed class Table { public Dictionary<int, Node> Rows = new Dictionary<int, Node>(); }

union Outcome(Many, Table, Node, int)
{
    public readonly int Count() => this switch { Many m => m.Nodes == null ? 0 : m.Nodes.Count, Table t => t.Rows.Count, Node => 1, int => 0 };
}

sealed class Holder { public Outcome Outcome; public Holder(Outcome outcome) { Outcome = outcome; } }

static class Program
{
    static Outcome Collect(int count)
    {
        var many = new Many { Nodes = new List<Node>(), Numbers = new int[count], Name = "many" };
        for (int i = 0; i < count; i++) { many.Nodes!.Add(new Node(i)); many.Numbers![i] = i * i; }
        return many;
    }

    static int Sum(in Outcome outcome)
    {
        int sum = 0;
        if (outcome is Many many)
        {
            foreach (var node in many.Nodes!) { sum += node.Value; }
            foreach (int number in many.Numbers!) { sum += number * 100; }
        }

        if (outcome is Table table)
        {
            foreach (var (key, node) in table.Rows) { sum += key * node.Value; }
        }

        return sum;
    }

    static void Add(ref Outcome outcome, Node node)
    {
        switch (outcome)
        {
            case Many many: many.Nodes!.Add(node); break;
            case Table table: table.Rows[node.Value] = node; break;
            default: outcome = node; break;
        }
    }

    static List<Node>? Nodes(Outcome outcome) => outcome is Many many ? many.Nodes : null;

    static void Main()
    {
        Outcome outcome = Collect(4);
        Console.WriteLine($"{outcome.Count()} {Sum(in outcome)}");
        Add(ref outcome, new Node(50));
        Console.WriteLine($"{outcome.Count()} {Sum(in outcome)}");
        List<Node>? nodes = Nodes(outcome);
        Console.WriteLine(nodes!.Count);

        outcome = new Table();
        Add(ref outcome, new Node(3));
        Add(ref outcome, new Node(4));
        Console.WriteLine($"{outcome.Count()} {Sum(in outcome)}");
        outcome = 1;
        Add(ref outcome, new Node(5));
        if (outcome is Node node) { nodes.Add(node); }
        Console.WriteLine($"{nodes.Count} {nodes[nodes.Count - 1].Value}");

        // A list of unions is a list of objects with one.
        var holders = new List<Holder> { new Holder(Collect(2)), new Holder(new Node(9)), new Holder(7) };
        int count = 0;
        foreach (var holder in holders) { count += holder.Outcome.Count(); }
        Console.WriteLine(count);
        holders.RemoveAt(0);
        holders[1].Outcome = Collect(3);
        Console.WriteLine($"{holders[1].Outcome.Count()} {holders[0].Outcome.Count()}");
        var array = new Holder?[2];
        array[0] = new Holder(Collect(5));
        if (array[0]!.Outcome is Many many) { many.Numbers![0] = 7; many.Nodes!.RemoveAt(0); }
        Console.WriteLine($"{array[0]!.Outcome.Count()} {Sum(in array[0]!.Outcome)}");
    }
}
