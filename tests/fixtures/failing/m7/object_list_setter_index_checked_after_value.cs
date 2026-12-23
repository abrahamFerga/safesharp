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
    static Item Create(int id)
    {
        Console.WriteLine(id);
        return new Item(id);
    }

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2) };
        list[2] = Create(3);
        return 0;
    }
}
