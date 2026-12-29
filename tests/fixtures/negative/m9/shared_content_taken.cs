using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        var item = Take(shared);
        Console.WriteLine(item.Number);
    }

    static Item Take(Shared<Item> shared)
    {
        return shared.Value;
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
