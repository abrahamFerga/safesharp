using System;

// Unions behind ref, in and out, and references to unions. Also a union in a union that is behind a reference.
sealed class Node
{
    public int Value;
    public Outcome Next;
    public Node(int value, Outcome next) { Value = value; Next = next; }
}

struct Good { public Node? Value; public int Count; public Good(Node? value, int count) { Value = value; Count = count; } }

union Outcome(Good, Node, int)
{
    public readonly int Look() => this switch
    {
        Good g => g.Count * 100 + (g.Value == null ? 0 : g.Value.Value),
        Node n => n.Value * 10 + n.Next.Look(),
        int i => i,
    };
}

sealed class Holder { public Outcome Field; public Holder(Outcome field) { Field = field; } public ref Outcome Slot() => ref Field; public ref readonly Outcome View => ref Field; }

static class Program
{
    static void Exchange(ref Outcome a, ref Outcome b)
    {
        Outcome c = a;
        a = b;
        b = c;
    }

    static bool TryMake(int number, out Outcome outcome)
    {
        outcome = number % 2 == 0 ? new Outcome(new Node(number, 1)) : new Outcome(new Good(null, number));
        return number < 4;
    }

    // Puts the union into a new node, and the node in its place.
    static void Wrap(ref Outcome outcome, int value) { outcome = new Node(value, outcome); }

    // Takes the next union out of the node and puts it in the place of the node.
    static bool TryUnwrap(ref Outcome outcome)
    {
        if (outcome is Node node)
        {
            outcome = node.Next;
            return true;
        }

        return false;
    }

    static int Depth(in Outcome outcome)
    {
        if (outcome is Node node) { return 1 + Depth(in node.Next); }
        return 0;
    }

    static void ChangeLast(ref Outcome outcome, int value)
    {
        if (outcome is Node node) { ChangeLast(ref node.Next, value); }
        else if (outcome is Good good) { outcome = new Good(good.Value, value); }
        else { outcome = value; }
    }

    static void Main()
    {
        Outcome a = new Node(1, 2);
        Outcome b = new Good(new Node(3, 4), 5);
        Exchange(ref a, ref b);
        Console.WriteLine($"{a.Look()} {b.Look()}");
        Wrap(ref a, 6);
        Wrap(ref a, 7);
        Console.WriteLine($"{a.Look()} {Depth(in a)}");
        ChangeLast(ref a, 8);
        Console.WriteLine(a.Look());
        while (TryUnwrap(ref a)) { Console.WriteLine(a.Look()); }
        ChangeLast(ref b, 9);
        Console.WriteLine(b.Look());

        int made = 0;
        while (TryMake(made, out var next))
        {
            Console.WriteLine(next.Look());
            made++;
        }

        TryMake(6, out a);
        Console.WriteLine(a.Look());

        var holder = new Holder(new Node(1, new Node(2, 3)));
        ref Outcome field = ref holder.Field;
        if (field is Node node)
        {
            ref Outcome inner = ref node.Next;
            inner = new Good(new Node(4, 5), 6);
            Console.WriteLine(inner.Look());
        }

        Console.WriteLine(field.Look());
        Exchange(ref field, ref b);
        Wrap(ref holder.Slot(), 5);
        Console.WriteLine($"{holder.Field.Look()} {holder.View.Look()} {b.Look()} {Depth(in holder.View)}");
        holder.Slot() = 12;
        ref readonly Outcome view = ref holder.View;
        Console.WriteLine(view is int number ? number : -1);
    }
}
