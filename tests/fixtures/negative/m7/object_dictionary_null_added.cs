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
        var map = new Dictionary<int, Item> { { 1, new Item(1) } };
        map.TryAdd(2, null!);
        return map.Count;
    }
}
