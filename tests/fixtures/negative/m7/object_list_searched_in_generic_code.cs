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
    static bool Has<T>(in List<T> list, T item) => list.Contains(item);

    static int Main()
    {
        var list = new List<int> { 1 };
        return Has(in list, 1) ? 1 : 0;
    }
}
