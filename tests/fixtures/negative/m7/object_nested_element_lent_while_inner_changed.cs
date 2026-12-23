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
        var first = outer[0][0];
        outer[0].Add(new Item(2));
        return first.Value;
    }
}
