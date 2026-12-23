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
    static void Give(out Item? item)
    {
        item = new Item(1);
    }

    static void Pass(ref Item? item) => Give(out item);

    static int Main()
    {
        Item? item = null;
        Pass(ref item);
        return 0;
    }
}
