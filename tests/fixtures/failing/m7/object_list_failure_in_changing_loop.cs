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
        foreach (var item in list)
        {
            item.Value /= 2 - item.Id;
            Console.WriteLine(item.Value);
        }

        return 0;
    }
}
