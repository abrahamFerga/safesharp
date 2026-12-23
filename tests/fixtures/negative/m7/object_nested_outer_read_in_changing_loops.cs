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
        var outer = new List<List<Item>> { new List<Item> { new Item(1) } };
        foreach (var items in outer)
        {
            foreach (var item in items)
            {
                item.Value += outer.Count;
            }
        }

        return outer[0][0].Value;
    }
}
