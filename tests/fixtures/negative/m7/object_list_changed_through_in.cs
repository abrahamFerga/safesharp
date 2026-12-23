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
    static void Change(in List<Item> list)
    {
        list[0].Value++;
    }

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2) };
        Change(in list);
        return list[0].Value;
    }
}
