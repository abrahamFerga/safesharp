using System;

// The union gets another value while the variable of the pattern is still used, so the variable has taken the old case.
sealed class Node { public int Value; public Node? Next; public Node(int value) { Value = value; } }

struct Good
{
    public Node? Value;
    public int Count;
    public string? Name;
    public Good(int value) { Value = new Node(value); Count = value; Name = "good " + value; }
}

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node)
{
    public readonly int Look() => this switch { Good g => g.Count, Bad b => b.Code, Node n => n.Value };

    public int Restart()
    {
        if (this is Good good)
        {
            this = new Bad(1);
            return good.Count * 100 + good.Value!.Value + Look() * 10000;
        }

        return 0;
    }
}

sealed class Holder
{
    public Outcome Field;
    public Outcome Property { get; set; }
    public Holder(Outcome outcome) { Field = outcome; Property = new Bad(0); }

    public string? Replace()
    {
        if (Field is Good good)
        {
            Field = new Node(good.Count + 1);
            return good.Name;
        }

        return null;
    }
}

static class Program
{
    static string? Through(ref Outcome outcome)
    {
        if (outcome is Good good)
        {
            outcome = new Bad(5);
            return good.Name + good.Value!.Value + outcome.Look();
        }

        return null;
    }

    static int Late(Outcome outcome, bool replace)
    {
        if (outcome is Node node)
        {
            if (replace) { outcome = new Good(3); } else { outcome = new Bad(2); }
            return node.Value * 10 + outcome.Look();
        }

        return -1;
    }

    static void Main()
    {
        Outcome outcome = new Good(4);
        if (outcome is Good good)
        {
            outcome = new Bad(3);
            Console.WriteLine($"{good.Count} {good.Value!.Value} {good.Name} {outcome.Look()}");
        }

        outcome = new Node(6);
        if (outcome is Node node)
        {
            outcome = new Good(1);
            node.Value++;
            Console.WriteLine($"{node.Value} {outcome.Look()}");
            outcome = node;
        }

        Console.WriteLine(outcome.Look());
        outcome = new Good(7);
        Console.WriteLine($"{outcome.Restart()} {outcome.Restart()} {outcome.Look()}");
        outcome = new Good(8);
        Console.WriteLine($"{Through(ref outcome)} {Through(ref outcome) ?? "none"} {outcome.Look()}");
        Console.WriteLine($"{Late(new Node(1), true)} {Late(new Node(1), false)} {Late(new Bad(1), false)}");

        var holder = new Holder(new Good(9));
        Console.WriteLine($"{holder.Replace()} {holder.Replace() ?? "none"} {holder.Field.Look()}");
        if (holder.Field is Node own)
        {
            holder.Field = new Bad(own.Value);
            own.Next = new Node(33);
            Console.WriteLine($"{holder.Field.Look()} {own.Next.Value}");
        }

        // The assigned value uses the variable for the last time, so the union could stay where it is.
        outcome = new Good(2);
        if (outcome is Good last) { outcome = new Bad(last.Count); }
        Console.WriteLine(outcome.Look());
    }
}
