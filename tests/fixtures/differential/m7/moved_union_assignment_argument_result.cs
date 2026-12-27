using System;

// A union with an object moves as a whole, with its tag and its numbers. A conversion moves the case into the union.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good
{
    public Node? Value;
    public int Count;
    public Good(Node? value, int count) { Value = value; Count = count; }
}

union Outcome(Good, Node, int)
{
    public readonly int Look() => this switch { Good g => g.Count * 100 + (g.Value == null ? 0 : g.Value.Value), Node n => n.Value * 10, int i => i };
}

static class Program
{
    static int Use(Outcome outcome) => outcome.Look();
    static Outcome Pass(Outcome outcome) => outcome;
    static Outcome OfNode(Node node) => node;
    static Outcome OfGood(int value) => new Good(new Node(value), value);
    static Outcome Choose(bool first, Outcome a, Outcome b) => first ? a : b;
    static int Two(Outcome a, Outcome b) => a.Look() * 1000 + b.Look();

    static Outcome Kinds(int i)
    {
        if (i == 0) { return new Node(1); }
        if (i == 1) { return new Good(null, 2); }
        if (i == 2) { return 3; }
        if (i == 3) { return new Outcome(new Good(new Node(4), 4)); }
        return (Outcome)new Node(5);
    }

    static void Main()
    {
        var node = new Node(20);
        node.Value = 21;
        Outcome outcome = node;
        Console.WriteLine(outcome.Look());

        Outcome other = outcome;
        outcome = new Good(new Node(1), 2);
        Console.WriteLine($"{outcome.Look()} {other.Look()}");
        outcome = other;
        Console.WriteLine(Use(outcome));
        outcome = 7;
        outcome = outcome;
        Console.WriteLine(outcome.Look());

        Console.WriteLine($"{Use(new Node(3))} {Use(new Good(null, 3))} {Use(4)} {Use(Pass(OfNode(new Node(5))))} {Use(Pass(Pass(OfGood(6))))}");
        Console.WriteLine(Two(OfGood(1), new Node(2)));
        for (int i = 0; i < 5; i++) { Console.WriteLine(Use(Kinds(i))); }
        for (int i = 0; i < 2; i++)
        {
            Console.WriteLine(Choose(i == 0, OfGood(8), new Node(9)).Look());
            Outcome chosen = i == 0 ? new Outcome(new Node(10)) : new Outcome(11);
            Console.WriteLine(chosen.Look());
        }

        Node? maybe = new Node(30);
        if (maybe != null) { outcome = maybe; }
        Console.WriteLine(outcome.Look());
        var good = new Good(new Node(1), 1);
        good.Count = 9;
        outcome = good;
        good = new Good(null, 4);
        Console.WriteLine($"{outcome.Look()} {good.Count}");
        Pass(outcome);
        _ = OfGood(12);
        outcome = OfGood(13);
        _ = outcome;
        Console.WriteLine(outcome.Look());
    }
}
