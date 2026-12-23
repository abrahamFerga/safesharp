using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

/// <summary>Remembers values that can be missing, also when T cannot be null.</summary>
sealed class History<T>
{
    private List<T?> _entries = new List<T?>();

    public int Count => _entries.Count;

    public T? this[int i] => _entries[i];

    public void Add(T? entry) { _entries.Add(entry); }

    public void Skip() { _entries.Add(default); }

    public int Missing()
    {
        int n = 0;
        foreach (var entry in _entries)
        {
            if (entry is null)
            {
                n++;
            }
        }

        return n;
    }
}

static class Program
{
    static List<T?> Pad<T>(T value, int length)
    {
        var list = new List<T?> { value };
        while (list.Count < length)
        {
            list.Insert(0, default);
        }

        return list;
    }

    static int Main()
    {
        var items = new History<Item>();
        items.Add(new Item(1));
        items.Skip();
        items.Add(null);
        items[0]!.Value++;
        Console.WriteLine(items.Count * 100 + items.Missing() * 10 + items[0]!.Id);
        Console.WriteLine(items[1] == null);

        // The same class with a type argument that has its own '?'.
        var maybe = new History<Item?>();
        maybe.Add(new Item(2));
        maybe.Skip();
        var first = maybe[0];
        Console.WriteLine(first is null ? -1 : first.Value + maybe.Missing());

        // For a value, 'T?' is 'T', and its default is not null.
        var numbers = new History<int>();
        numbers.Add(7);
        numbers.Skip();
        Console.WriteLine(numbers[0] * 100 + numbers[1] * 10 + numbers.Missing());

        var padded = Pad(new Item(3), 3);
        Console.WriteLine(padded[0] is null && padded[1] is null);
        foreach (var item in padded)
        {
            if (item != null)
            {
                item.Value -= 5;
            }
        }

        List<Item?> same = padded;
        same.RemoveAt(0);
        Console.WriteLine(same[1]!.Value + Pad(4, 2)[1]);
        return items[0]!.Value + same.Count;
    }
}
