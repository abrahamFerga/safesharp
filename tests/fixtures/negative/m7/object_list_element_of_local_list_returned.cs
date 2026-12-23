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
    static Item First()
    {
        var list = new List<Item> { new Item(1) };
        return list[0];
    }

    static int Main()
    {
        return First().Value;
    }
}
