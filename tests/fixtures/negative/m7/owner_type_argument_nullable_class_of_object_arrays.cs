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

sealed class Box<T>
{
    public T? Value;
}

static class Program
{
    static int Main()
    {
        Box<Item[]>? box = null;
        return 0;
    }
}
