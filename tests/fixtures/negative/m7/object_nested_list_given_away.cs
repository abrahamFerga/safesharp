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
        var rows = new List<List<int>> { new List<int> { 1, 2 }, new List<int> { 3 } };
        List<int> row = rows[0];
        rows.Add(row);
        return rows.Count;
    }
}
