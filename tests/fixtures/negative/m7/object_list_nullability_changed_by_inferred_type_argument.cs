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
    static void Join<T>(ref List<T> target, List<T> source)
    {
        foreach (var item in source)
        {
            Console.WriteLine(item is null);
        }

        target = source;
    }

    static int Main()
    {
        var list = new List<Item> { new Item(1) };
        Join(ref list, new List<Item?> { null });
        return list[0].Value;
    }
}
