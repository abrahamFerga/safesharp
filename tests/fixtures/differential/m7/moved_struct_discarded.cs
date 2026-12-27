using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Slot
{
    public Node? Node;
    public int Count;
    public Slot(int value) { Node = new Node(value); Count = value; }
}

struct Outer { public Slot Slot; public string? Name; }

sealed class Shelf { public Slot Slot = new Slot(4); }

static class Program
{
    static Slot Make(int value) { Console.WriteLine("make " + value); return new Slot(value); }

    static int Look(in Slot slot, ref Slot other)
    {
        _ = slot;
        _ = other;
        _ = slot.Node;
        return slot.Count + other.Node!.Value;
    }

    static int Main()
    {
        // Nothing moves into a discard.
        var a = new Slot(1);
        _ = a;
        _ = a;
        Console.WriteLine($"{a.Count} {a.Node!.Value}");
        _ = a.Node;
        Console.WriteLine(a.Node!.Value);
        _ = Make(2);
        _ = Make(3).Node;

        var outer = new Outer { Slot = a, Name = "outer" };
        _ = outer.Slot;
        _ = outer;
        Console.WriteLine($"{outer.Slot.Node!.Value} {outer.Name}");
        var shelf = new Shelf();
        _ = shelf.Slot;
        Console.WriteLine(Look(in outer.Slot, ref shelf.Slot));
        for (int i = 0; i < 3; i++) { _ = outer; }
        Console.WriteLine(shelf.Slot.Count + outer.Slot.Count);
        return 0;
    }
}
