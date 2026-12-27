using System;

// The case is lent or taken on every way on which the pattern matched, and only there.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good
{
    public Node? Value;
    public int Count;
    public Good(int value) { Value = new Node(value); Count = value; }
}

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node)
{
    public readonly int Look() => this switch { Good g => g.Count, Bad b => b.Code, Node n => n.Value };
}

static class Program
{
    static int UseNode(Node? node) => node == null ? 0 : node.Value;

    // The second condition is false: the union is complete, because the variable only looks.
    static int Narrow(Outcome outcome)
    {
        if (outcome is Good good && good.Count > 3) { return good.Value!.Value * 100; }
        return outcome.Look();
    }

    // Taken by a second pattern, after the condition.
    static int TakeInside(Outcome outcome)
    {
        if (outcome is Good good && good.Count > 3)
        {
            if (outcome is Good taken) { return UseNode(taken.Value) * 1000; }
        }

        return outcome.Look();
    }

    static int Not(Outcome outcome)
    {
        if (outcome is not Node node) { return -outcome.Look(); }
        return UseNode(node);
    }

    static int NotOr(Outcome outcome)
    {
        if (outcome is not Good good || good.Count < 3) { return outcome.Look(); }
        return good.Count * 10 + outcome.Look();
    }

    static int Both(Outcome a, Outcome b)
    {
        if (a is Good good && b is Node node)
        {
            good.Value!.Value += node.Value;
            return UseNode(node) + UseNode(good.Value) * 100;
        }

        return 0;
    }

    static int BothLent(ref Outcome a, ref Outcome b)
    {
        if (a is Good good && b is Node node) { node.Value += good.Count; }
        return a.Look() * 100 + b.Look();
    }

    static int Chosen(Outcome outcome)
    {
        if ((outcome is Node node ? true : false) && node.Value == 7) { return UseNode(node); }
        return 1;
    }

    static int ChosenAndLent(Outcome outcome)
    {
        if ((outcome is Node node ? node.Value > 2 : false) && node.Value < 9) { node.Value++; }
        return outcome.Look();
    }

    static int Negated(Outcome outcome)
    {
        if (!(outcome is Node node)) { return 0; }
        return UseNode(node);
    }

    static int Compared(Outcome outcome)
    {
        if ((outcome is Node node) == true) { return outcome is Node ? 2 : 1; }
        return 0;
    }

    static int AsValue(Outcome outcome)
    {
        bool large = outcome is Good good && good.Count > 4;
        int count = outcome is Good other ? other.Count : outcome.Look() * 2;
        return (large ? 1000 : 0) + count;
    }

    static Node? Result(Outcome outcome) => outcome is Good good ? good.Value : null;

    static int ElseIf(Outcome outcome)
    {
        if (outcome is Bad bad) { return bad.Code; }
        else if (outcome is Node node) { return UseNode(node) * 10; }
        else if (outcome is Good good) { return UseNode(good.Value) * 100; }
        return -1;
    }

    static Outcome Make(int kind, int value)
    {
        if (kind == 0) { return new Good(value); }
        if (kind == 1) { return new Bad(value); }
        return new Node(value);
    }

    static void Main()
    {
        for (int i = 0; i < 9; i++)
        {
            int k = i % 3;
            Console.WriteLine($"{i}: {Narrow(Make(k, i))} {TakeInside(Make(k, i))} {Not(Make(k, i))} {NotOr(Make(k, i))}"
                + $" {Chosen(Make(k, i + 2))} {ChosenAndLent(Make(k, i))} {Negated(Make(k, i))} {Compared(Make(k, i))} {AsValue(Make(k, i))} {ElseIf(Make(k, i))}");
            Node? result = Result(Make(k, i));
            Console.WriteLine($"{(result == null ? "none" : $"{result.Value}")} {Both(Make(0, i), Make(k, 1))}");
            Outcome a = Make(0, i), b = Make(k, 2);
            Console.WriteLine($"{BothLent(ref a, ref b)} {BothLent(ref a, ref b)}");
        }
    }
}
