using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

struct Slot
{
    private Node? _node;
    private List<int>? _items;
    public int Count;

    public Slot(Node? node, int count)
    {
        _node = node;
        _items = new List<int> { count, count + 1 };
        Count = count;
    }

    public readonly Node? Get() => _node;
    public readonly Node? Node => _node;
    public Node? Property => _node;
    public readonly List<int>? Items => _items;
    public Node? Changed() { Count++; return _node; }
}

sealed class Shelf
{
    public Slot Slot;
    public Shelf(Slot slot) { Slot = slot; }
    public Node? First() => Slot.Get();
    public ref readonly Slot Current => ref Slot;
}

static class Program
{
    static Slot Make(int value) => new Slot(new Node(value, null), value);

    static int Look(in Slot slot) => slot.Get()!.Value + slot.Node!.Value * 100 + slot.Items!.Count;

    static int Main()
    {
        var slot = Make(3);
        Console.WriteLine($"{slot.Get()!.Value} {slot.Node!.Value} {slot.Property!.Value} {slot.Items!.Count} {slot.Get() == null}");
        Console.WriteLine(Look(in slot));
        var lent = slot.Node;
        if (lent != null) { Console.WriteLine(lent.Value + slot.Count); }

        // The struct can change again after the last use of the lent object.
        slot.Count = 50;
        var changed = slot.Changed();
        Console.WriteLine(changed == null ? "none" : $"{changed.Value}");
        Console.WriteLine(slot.Count);

        var shelf = new Shelf(slot);
        Console.WriteLine($"{shelf.First()!.Value} {shelf.Current.Node!.Value} {shelf.Current.Count} {Look(in shelf.Current)}");
        shelf.Slot = new Slot(null, 1);
        Console.WriteLine($"{shelf.First() == null} {shelf.Current.Get() == null} {shelf.Current.Items!.Count}");
        shelf.Slot = new Slot(new Node(1, new Node(2, null)), 1);
        Console.WriteLine(shelf.First()!.Next!.Value);
        return 0;
    }
}
