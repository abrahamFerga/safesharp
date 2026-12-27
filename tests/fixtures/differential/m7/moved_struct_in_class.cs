using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Part
{
    public Node? Node;
    public string? Name;
    public int Size { get; set; }

    public Part(int value, string name) { Node = new Node(value); Name = name; Size = value; }

    public readonly string Show() => $"{(Node == null ? "none" : $"{Node.Value}")}/{Name ?? "-"}/{Size}";
    public void Grow() { Size++; if (Node != null) { Node.Value++; } }
}

sealed class Shelf
{
    public Part Open;
    public Part Property { get; set; }
    private readonly Part _fixed;
    private Part _hidden = new Part(8, "hidden");

    public Shelf(Part open, int value)
    {
        Open = open;
        _fixed = new Part(value, "fixed");
        _fixed.Grow();
    }

    public string Show() => $"{Open.Show()} {Property.Show()} {_fixed.Show()} {_hidden.Show()}";

    public Part Exchange(Part part)
    {
        var old = _hidden;
        _hidden = part;
        return old;
    }

    public void Turn()
    {
        var open = Open;
        Open = _hidden;
        _hidden = open;
        Open.Grow();
    }

    public void Lend() { Change(ref Open); }

    private static void Change(ref Part part) { part.Grow(); part.Name = part.Name + "+"; }
}

static class Program
{
    static int Main()
    {
        var shelf = new Shelf(new Part(1, "open"), 5);
        Console.WriteLine(shelf.Show());
        shelf.Property = new Part(2, "property");
        shelf.Open.Grow();
        shelf.Open.Node!.Value += 10;
        shelf.Lend();
        Console.WriteLine(shelf.Show());

        var old = shelf.Exchange(new Part(3, "new"));
        Console.WriteLine(old.Show());
        shelf.Turn();
        Console.WriteLine(shelf.Show());
        Console.WriteLine($"{shelf.Property.Name} {shelf.Property.Size} {shelf.Property.Node!.Value} {shelf.Property.Node == null}");
        shelf.Property = shelf.Exchange(old);
        Console.WriteLine(shelf.Show());

        // Moved out of a field of an object that nobody lends, and put back.
        var open = shelf.Open;
        open.Grow();
        shelf.Open = open;
        Console.WriteLine(shelf.Show());
        shelf.Open = default;
        Console.WriteLine(shelf.Show());

        var list = new List<Shelf>();
        for (int i = 0; i < 4; i++) { list.Add(new Shelf(default, i)); list[i].Open.Name = "n" + i; list[i].Turn(); }
        foreach (var s in list) { s.Open.Grow(); }
        list.RemoveAt(1);
        foreach (var s in list) { Console.WriteLine(s.Show()); }
        var shelves = new Shelf?[] { new Shelf(new Part(6, "six"), 6), null };
        shelves[0]!.Turn();
        var six = shelves[0]!.Exchange(default);
        shelves[1] = new Shelf(six, 7);
        Console.WriteLine($"{shelves[0]!.Show()} {shelves[1]!.Show()}");
        return 0;
    }
}
