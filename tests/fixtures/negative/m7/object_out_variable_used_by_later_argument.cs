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
    static int Two(out Item? item, int value)
    {
        item = new Item(value);
        return value;
    }

    static int Main()
    {
        Item? p = new Item(1);
        return Two(out p, p!.Value);
    }
}
