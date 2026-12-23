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
    static Item ClearAndCount(ref List<Item> list)
    {
        int count = list.Count;
        list.Clear();
        return new Item(count);
    }

    static int Main()
    {
        var list = new List<Item> { new Item(7), new Item(8), new Item(9) };
        list.Add(ClearAndCount(ref list));
        Console.WriteLine(list.Count);
        return list[0].Id;
    }
}
