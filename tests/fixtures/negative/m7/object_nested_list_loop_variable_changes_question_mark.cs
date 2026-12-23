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
        var rows = new List<List<Item>> { new List<Item> { new Item(1) } };
        foreach (List<Item?> row in rows)
        {
            Console.WriteLine(row.Count);
        }

        return 0;
    }
}
