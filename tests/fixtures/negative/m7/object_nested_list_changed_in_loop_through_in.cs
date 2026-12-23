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
    static void Change(in List<List<Item>> outer)
    {
        foreach (var items in outer)
        {
            foreach (var item in items)
            {
                item.Value++;
            }
        }
    }

    static int Main()
    {
        var outer = new List<List<Item>> { new List<Item> { new Item(1) } };
        Change(in outer);
        return outer[0][0].Value;
    }
}
