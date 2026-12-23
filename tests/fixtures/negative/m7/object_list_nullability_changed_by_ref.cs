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
    static void AddNull(ref List<Item?> list) => list.Add(null);

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2) };
        AddNull(ref list);
        return list[1].Value;
    }
}
