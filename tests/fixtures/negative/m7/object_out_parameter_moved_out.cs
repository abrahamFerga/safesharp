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
    static void Consume(Item item)
    {
    }

    static void Give(out Item? item)
    {
        item = new Item(1);
        Consume(item!);
    }

    static int Main()
    {
        Give(out var item);
        return item == null ? 0 : 1;
    }
}
