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
    static List<T> Twice<T>(T value)
    {
        var list = new List<T>();
        list.Add(value);
        list.Insert(0, value);
        return list;
    }

    static int Main()
    {
        var rows = Twice(new List<int> { 1 });
        return rows.Count;
    }
}
