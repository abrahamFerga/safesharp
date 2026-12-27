using System;

// The tested value is read once and before everything else. Arguments and assigned values happen in the order of C#.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good { public Node? Value; public int Count; public Good(int value) { Value = new Node(value); Count = value; } }

union Outcome(Good, Node, int)
{
    public readonly int Look() => this switch { Good g => g.Count, Node n => n.Value * 10, int i => i };
}

sealed class Counter
{
    public int Calls;
    public Outcome Last = 0;
    public Outcome Next()
    {
        Calls++;
        Console.Write($"[{Calls}]");
        if (Calls % 2 == 0) { return new Node(Calls); }
        return new Good(Calls);
    }

    public ref Outcome Slot(int number) { Console.Write($"<{number}>"); return ref Last; }
}

static class Program
{
    static int Say(int value) { Console.Write($"({value})"); return value; }
    static int Clear(ref Outcome outcome) { Console.Write("(clear)"); outcome = 0; return 5; }
    static int Two(int a, int b) => a * 1000 + b;
    static int Three(Outcome a, int b, Outcome c) => a.Look() * 10000 + b * 100 + c.Look();
    static Outcome Shown(Outcome outcome) { Console.Write($"({outcome.Look()})"); return outcome; }

    static void Main()
    {
        var counter = new Counter();
        if (counter.Next() is Good good && Say(good.Count) == 1 && counter.Next() is Node node) { Console.WriteLine(node.Value); }
        Console.WriteLine(counter.Next() switch { Node n => Say(n.Value), Good g => Say(g.Count) + Say(7), int i => i });
        switch (counter.Next())
        {
            case Good g: Console.WriteLine($"good {g.Count}"); break;
            case Node n: Console.WriteLine($"node {n.Value}"); break;
        }

        // The number is read before the union changes.
        Outcome outcome = new Good(6);
        Console.WriteLine(Two(outcome is Good a ? a.Count : 0, Clear(ref outcome)));
        outcome = new Node(3);
        Console.WriteLine((outcome is Node b ? Say(b.Value) : 0) + Clear(ref outcome) + outcome.Look());

        Console.WriteLine(Three(Shown(new Good(1)), Say(2), Shown(new Node(3))));
        counter.Slot(1) = Shown(new Node(4));
        counter.Slot(2) = new Good(Say(5));
        Console.WriteLine(counter.Last.Look());

        // The old case is moved into the new one before the assignment.
        outcome = new Good(8);
        if (outcome is Good c) { c.Count += Say(1); outcome = c; }
        Console.WriteLine(outcome.Look());
        bool both = Say(0) == 1 && outcome is Good;
        Console.WriteLine($"{both} {outcome.Look()}");
    }
}
