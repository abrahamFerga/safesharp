using System;

// A field or automatic property of such a union needs no initializer, if each constructor assigns it.
sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Good { public Node? Value; public int Count; public Good(int value) { Value = new Node(value); Count = value; } }

union Outcome(Good, Node, int)
{
    public readonly int Look() => this switch { Good g => g.Count * 100 + (g.Value == null ? 0 : g.Value.Value), Node n => n.Value * 10, int i => i };
    public void Clear() { this = 0; }
}

sealed class Shelf
{
    public Outcome Field;
    private readonly Outcome _fixed;
    public Outcome Property { get; set; }
    public Outcome ReadOnly { get; }
    public Outcome Given = new Good(1);

    public Shelf(int value, bool isNode)
    {
        if (isNode) { Field = new Node(value); } else { Field = value; }
        _fixed = new Good(value);
        Property = new Node(value + 1);
        ReadOnly = new Node(value + 2);

        // From here on, the constructor can use the fields like any method.
        if (Field is Node node) { node.Value++; }
        if (Given is Good good) { Given = new Node(good.Count + 50); }
        value = Field.Look();
        Field.Clear();
        Field = value;
    }

    public int Fixed() => _fixed.Look();

    public Outcome Exchange(Outcome outcome)
    {
        Outcome old = Field;
        Field = outcome;
        return old;
    }

    public int Sum() => Field.Look() + Fixed() + Property.Look() + ReadOnly.Look() + Given.Look();
}

sealed class Pair
{
    public Outcome First;
    public Outcome Second;
    public Pair(Outcome first, Outcome second) { First = first; Second = second; }

    public void Turn()
    {
        Outcome first = First;
        First = Second;
        Second = first;
    }
}

static class Program
{
    static void Main()
    {
        var shelf = new Shelf(2, true);
        Console.WriteLine($"{shelf.Field.Look()} {shelf.Fixed()} {shelf.Property.Look()} {shelf.ReadOnly.Look()} {shelf.Given.Look()} {shelf.Sum()}");
        Console.WriteLine(new Shelf(2, false).Sum());
        Console.WriteLine(shelf.Exchange(new Good(4)).Look());
        Console.WriteLine(shelf.Exchange(new Node(6)).Look());
        shelf.Property = new Good(7);
        if (shelf.Property is Good good && shelf.ReadOnly is Node node) { Console.WriteLine(good.Count + node.Value); }
        shelf.Field.Clear();
        Console.WriteLine($"{shelf.Field.Look()} {shelf.Property.Look()}");

        // The field moves out of an object that is used no more, or gets another union.
        Outcome taken = shelf.Given;
        shelf.Given = 3;
        Console.WriteLine($"{taken.Look()} {shelf.Given.Look()} {shelf.Sum()}");
        var pair = new Pair(new Node(1), new Good(2));
        pair.Turn();
        Console.WriteLine($"{pair.First.Look()} {pair.Second.Look()}");
        Outcome last = pair.First;
        Console.WriteLine($"{last.Look()} {pair.Second.Look()}");
    }
}
