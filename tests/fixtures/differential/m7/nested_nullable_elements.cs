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

static class Program
{
    static int Main()
    {
        var inner = new List<List<Item?>> { new List<Item?> { null, new Item(1) } };
        inner[0].Add(null);
        foreach (var items in inner)
        {
            foreach (Item? item in items)
            {
                Console.WriteLine(item == null ? 0 : item.Value);
            }
        }

        var outer = new List<List<Item>?> { null, new List<Item> { new Item(2) } };
        outer.Add(null);
        int count = 0;
        foreach (List<Item>? items in outer)
        {
            if (items != null)
            {
                count += items.Count;
                items[0].Value++;
            }
        }

        Console.WriteLine(outer[1]![0].Value);
        outer[1] = null;
        outer[0] = new List<Item> { new Item(3), new Item(4) };
        Console.WriteLine(outer[0]!.Count);

        var arrays = new List<int[]?> { null, new int[4] };
        arrays[1]![3] = 5;
        Console.WriteLine(arrays[1]![3] + arrays[1]!.Length);
        return count + outer.Count;
    }
}
