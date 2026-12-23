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
    static List<Item> Create()
    {
        return new List<Item?>();
    }

    static int Main()
    {
        return Create().Count;
    }
}
