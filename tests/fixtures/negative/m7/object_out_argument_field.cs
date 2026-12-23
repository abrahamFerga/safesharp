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

sealed class Holder
{
    public Item? Item;
}

static class Program
{
    static void Give(out Item? item)
    {
        item = new Item(1);
    }

    static int Main()
    {
        var holder = new Holder();
        Give(out holder.Item);
        return 0;
    }
}
