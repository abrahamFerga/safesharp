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
        var rows = new List<List<int>>();
        var row = new List<int>();
        rows.Add(row);
        row.Add(1);
        return rows[0].Count;
    }
}
