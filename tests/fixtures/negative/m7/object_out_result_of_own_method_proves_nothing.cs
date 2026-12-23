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
    static bool TryGet(out Item? item)
    {
        item = null;
        return true;
    }

    static int Main()
    {
        return TryGet(out var item) ? item.Value : 0;
    }
}
