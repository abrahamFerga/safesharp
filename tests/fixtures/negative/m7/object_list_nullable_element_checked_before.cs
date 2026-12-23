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
    static int Main()
    {
        var list = new List<Item?> { new Item(1), null };
        if (list[0] != null)
        {
            return list[0].Value;
        }

        return 0;
    }
}
