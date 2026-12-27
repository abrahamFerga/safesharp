using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Slot
{
    public Node? Node;
    public string? Name;
    public int Count;
    public Slot(int value) { Node = new Node(value); Name = "s" + value; Count = value; }
    public readonly int Plus(int value) => Count * 100 + value;
    public readonly int At(int value) => (Node == null ? 0 : Node.Value) * 100 + value;
}

struct Outer { public Slot Inner; public Slot Own { get; set; } }

sealed class Shelf
{
    public Slot Slot { get; set; }
    public Outer Outer { get; set; }
    public Slot Field;
    public Shelf(int value)
    {
        Slot = new Slot(value);
        Field = new Slot(value + 1);
        Outer = new Outer { Inner = new Slot(value + 2), Own = new Slot(value + 3) };
    }

    public int Reset() { Field = new Slot(50); Slot = new Slot(60); return 5; }
}

static class Program
{
    static int Main()
    {
        var shelf = new Shelf(1);
        for (int i = 0; i < 2; i++)
        {
            Console.WriteLine($"{shelf.Slot.Count} {shelf.Slot.Name} {shelf.Slot.Node!.Value} {shelf.Slot.Node == null}");
            Console.WriteLine($"{shelf.Outer.Inner.Count} {shelf.Outer.Inner.Node!.Value} {shelf.Outer.Own.Name} {shelf.Outer.Own.Node!.Value}");
        }

        // The object is the same in every copy.
        shelf.Slot.Node!.Value = 9;
        shelf.Outer.Inner.Node!.Value += 10;
        int number = 3;
        Console.WriteLine($"{shelf.Slot.Plus(4)} {shelf.Slot.At(number + 1)} {shelf.Outer.Inner.At(number)} {shelf.Outer.Own.Plus(shelf.Slot.Count)}");

        // A field is no copy: the method sees what the argument has changed.
        Console.WriteLine($"{shelf.Field.Plus(shelf.Reset())} {shelf.Slot.Count}");
        shelf = new Shelf(2);
        Console.WriteLine($"{shelf.Field.At(shelf.Reset())} {shelf.Slot.Node!.Value}");
        shelf.Slot = default;
        Console.WriteLine($"{shelf.Slot.Count} {shelf.Slot.Name ?? "none"} {shelf.Slot.Node == null} {shelf.Slot.At(1)}");
        return 0;
    }
}
