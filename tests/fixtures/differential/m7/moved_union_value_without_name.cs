using System;

// Nobody can see such a union after the test, so the variable of the pattern owns the case, also if it only looks.
sealed class Node { public int Value; public Node? Next; public Node(int value) { Value = value; } }

struct Good
{
    public Node? Value;
    public int Count;
    public Good(int value) { Value = new Node(value); Count = value; }
    public void Bump() { Count++; }
}

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node)
{
    public readonly int Look() => this switch { Good g => g.Count, Bad b => b.Code, Node n => n.Value };
}

sealed class Holder
{
    public Outcome Field;
    public Holder(Outcome outcome) { Field = outcome; }
    public Holder Fresh => new Holder(new Node(77));
    public Outcome Made => new Good(Field.Look() + 1);
    public Holder? Self() => this;
}

static class Program
{
    static Outcome Make(int value)
    {
        Console.Write($"make {value}; ");
        if (value % 3 == 0) { return new Good(value); }
        if (value % 3 == 1) { return new Node(value); }
        return new Bad(value);
    }

    static Holder MakeHolder(int value) => new Holder(Make(value));

    static Node? Keep(Node? node) => node;

    static void Main()
    {
        for (int i = 3; i < 6; i++)
        {
            if (Make(i) is Good good && good.Count == i) { Console.WriteLine($"{good.Count} {good.Value!.Value}"); }
            else if (Make(i) is Node node) { Console.WriteLine(node.Value); }
            else { Console.WriteLine(Make(i) is Bad); }
        }

        // The variable lives on after the value that it came from.
        Node? kept = null;
        if (Make(4) is Node first) { first.Next = new Node(40); kept = first; }
        Console.WriteLine(kept!.Next!.Value);
        if (Make(6) is Good changed)
        {
            changed.Bump();
            kept.Next = changed.Value;
            changed.Value = null;
            Console.WriteLine($"{changed.Count} {kept.Next!.Value}");
        }

        if (MakeHolder(7).Field is Node held) { held.Value++; Console.WriteLine(held.Value); }
        if (MakeHolder(9).Self()!.Field is Good lent) { lent.Value!.Value++; Console.WriteLine(lent.Value.Value + lent.Count); }
        var holder = new Holder(new Bad(10));
        if (holder.Made is Good made) { holder.Field = new Bad(0); Console.WriteLine($"{made.Count} {holder.Field.Look()}"); }
        if (holder.Fresh.Field is Node fresh) { Console.WriteLine(Keep(fresh)!.Value); }
        if (new Outcome(new Node(11)) is Node created) { Console.WriteLine(created.Value); }
        Console.WriteLine(new Outcome(new Good(12)) is Good);

        // The condition moves the union that it chooses. The other one stays.
        for (int i = 0; i < 2; i++)
        {
            Outcome a = new Node(20);
            Outcome b = new Good(21);
            if ((i == 0 ? a : b) is Node chosen) { chosen.Value += 100; Console.WriteLine(chosen.Value); }
            else { Console.WriteLine("good"); }
        }

        switch (Make(13))
        {
            case Good g: Console.WriteLine(g.Count); break;
            case Node n: Console.WriteLine(Keep(n)!.Value); break;
            default: Console.WriteLine("bad"); break;
        }

        Console.WriteLine(Make(15) switch { Good g => g.Value!.Value, Bad => 0, Node n => n.Value });
    }
}
