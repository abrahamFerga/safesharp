using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        var keep = new Keep(shared.Value);
        Console.WriteLine(keep.Item.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}

sealed class Keep
{
    public Item Item;

    public Keep(Item item)
    {
        Item = item;
    }
}
