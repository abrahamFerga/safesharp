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
    static void Give(out Item item)
    {
        item = new Item(1);
    }

    static int Main()
    {
        Give(out var item);
        return item.Value;
    }
}
