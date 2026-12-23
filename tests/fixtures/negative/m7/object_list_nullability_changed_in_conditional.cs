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
        var list = new List<Item> { new Item(1), new Item(2) };
        bool isLong = list.Count > 1;
        List<Item> other = isLong ? new List<Item?>() : new List<Item>();
        return other.Count;
    }
}
