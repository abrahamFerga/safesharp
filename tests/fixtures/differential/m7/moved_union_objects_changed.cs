using System;

// An object behind the variable is no copy in C#: a change of it is seen in the union, wherever the union is.
sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
    public void Raise(int by) { Value += by; }
}

struct Good
{
    public Node? Value;
    public int[]? Numbers;
    public Good(int value) { Value = new Node(value, null); Numbers = new int[] { value, value + 1 }; }
}

struct Bad { public int Code; public Bad(int code) { Code = code; } }

union Outcome(Good, Bad, Node)
{
    public readonly int Look() => this switch
    {
        Good g => g.Value!.Value * 100 + g.Numbers![0] * 10 + g.Numbers[1],
        Bad b => b.Code,
        Node n => n.Value * 10 + (n.Next == null ? 0 : n.Next.Value),
    };

    public void Raise()
    {
        if (this is Good good) { good.Value!.Raise(1); }
        if (this is Node node) { node.Raise(1); }
    }

    // Lends the object, which stays in the union.
    public readonly Node? Object()
    {
        if (this is Good good) { return good.Value; }
        if (this is Node node) { return node; }
        return null;
    }
}

sealed class Holder
{
    public Outcome Field;
    public readonly Outcome Fixed;
    public Outcome Property { get; set; }
    public Holder(Outcome a, Outcome b, Outcome c) { Field = a; Fixed = b; Property = c; }
}

static class Program
{
    static void Change(ref Outcome outcome, int value)
    {
        switch (outcome)
        {
            case Good good:
                good.Value!.Value = value;
                good.Numbers![1] = value;
                break;
            case Node node:
                node.Value = value;
                node.Next = new Node(value + 1, null);
                break;
        }
    }

    static void Start(out Outcome outcome)
    {
        outcome = new Node(1, null);
        if (outcome is Node node) { node.Raise(2); }
    }

    static Node? Last(Node? node) => node;

    static void Main()
    {
        Outcome outcome = new Good(1);
        if (outcome is Good good)
        {
            good.Value!.Value = 5;
            good.Numbers![0]++;
            Console.WriteLine(good.Value.Value);
        }

        Console.WriteLine(outcome.Look());
        outcome.Raise();
        outcome.Object()!.Value += 10;
        Console.WriteLine(outcome.Look());
        Change(ref outcome, 7);
        Console.WriteLine(outcome.Look());

        Start(out outcome);
        Console.WriteLine(outcome.Look());
        Change(ref outcome, 4);
        outcome.Raise();
        Console.WriteLine($"{outcome.Look()} {outcome.Object()!.Next!.Value}");

        // The next object goes away and another one comes; the union still has the node.
        if (outcome is Node first) { first.Next = null; first.Next = new Node(9, null); }
        Console.WriteLine(outcome.Look());
        if (outcome is Node second && second.Next != null) { second.Next.Raise(1); second.Next.Next = new Node(3, null); }
        Console.WriteLine(outcome.Look());

        var holder = new Holder(new Good(2), new Node(3, null), new Good(4));
        if (holder.Field is Good field) { field.Value!.Raise(1); }
        if (holder.Fixed is Node fixedNode) { Console.WriteLine(fixedNode.Value); }
        if (holder.Property is Good property) { Console.WriteLine(property.Numbers![1]); }
        ref Outcome same = ref holder.Field;
        if (same is Good through) { through.Value!.Raise(1); }
        Console.WriteLine($"{same.Look()} {holder.Fixed.Look()} {holder.Property.Look()}");
        same = new Node(6, null);
        Console.WriteLine(Last(new Node(1, null))!.Value + holder.Field.Look());
        holder.Property = new Bad(5);
        Console.WriteLine(holder.Property.Look());
    }
}
