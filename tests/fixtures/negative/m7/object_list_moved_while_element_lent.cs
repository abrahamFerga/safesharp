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
    static int Count(List<Item> list) => list.Count;

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2) };
        var first = list[0];
        int count = Count(list);
        return first.Value + count;
    }
}
