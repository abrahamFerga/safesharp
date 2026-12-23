using System;
using System.Collections.Generic;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value => _value;
}

static class Program
{
    static bool Give<T>(T value, bool give, out T? result)
    {
        result = default;
        if (give)
        {
            result = value;
        }

        return give;
    }

    static bool GiveBox<T>(T value, out Box<T>? result)
    {
        result = new Box<T>(value);
        return true;
    }

    // Each in a method of its own: a loop can make the C# compiler look twice, and then it does know.
    static int Objects()
    {
        Give(new List<Item> { new Item(3), new Item(4) }, true, out var items);
        if (items == null) { return 0; }
        items.Add(new Item(5));
        return items[0].Value + items[2].Value;
    }

    static int ObjectsOrNull()
    {
        Give(new List<Item?> { new Item(6), null }, true, out var items);
        if (items == null) { return 0; }
        items.Add(null);
        var first = items[0];
        return items.Count + (first == null ? 100 : first.Value) + (items[2] == null ? 10 : 0);
    }

    static int Array()
    {
        Give(new Item?[3], true, out var items);
        if (items == null) { return 0; }
        items[1] = new Item(7);
        return items.Length;
    }

    static bool Nested()
    {
        GiveBox(new Box<Item?>(null), out var box);
        return box != null && box.Value.Value == null;
    }

    static int Removed(ref Dictionary<int, List<Item>> map)
    {
        map.Remove(1, out var removed);
        return removed == null ? -1 : removed[0].Value;
    }

    static bool Missing()
    {
        Give(new List<Item>(), false, out var items);
        return items == null;
    }

    static int Main()
    {
        Console.WriteLine(Objects());
        Console.WriteLine(ObjectsOrNull());
        Console.WriteLine(Array());
        Console.WriteLine(Nested());
        var map = new Dictionary<int, List<Item>>();
        map[1] = new List<Item> { new Item(8) };
        Console.WriteLine(Removed(ref map));
        Console.WriteLine(Removed(ref map));
        Console.WriteLine(Missing());
        return Objects() + Array();
    }
}
