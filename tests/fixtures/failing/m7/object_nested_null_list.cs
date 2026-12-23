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
        var lists = new List<List<int>?> { null };
        Console.WriteLine(lists.Count);
        lists[0]!.Add(1);
        return lists.Count;
    }
}
