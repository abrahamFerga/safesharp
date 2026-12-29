using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var holder = new Holder(new Shared<Item>(new Item()));
        var item = holder.Shared.Value;
        holder.Reset();
        Console.WriteLine(item.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}

sealed class Holder
{
    public Shared<Item> Shared;

    public Holder(Shared<Item> shared)
    {
        Shared = shared;
    }

    public void Reset()
    {
        Shared = new Shared<Item>(new Item());
    }
}
