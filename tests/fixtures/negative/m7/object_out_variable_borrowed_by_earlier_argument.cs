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
    static int Copy(in Item? from, out Item? to)
    {
        to = new Item(2);
        return from!.Value;
    }

    static int Main()
    {
        Item? p = new Item(1);
        return Copy(in p, out p);
    }
}
