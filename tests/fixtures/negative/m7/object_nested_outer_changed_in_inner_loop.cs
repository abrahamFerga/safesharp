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
        int sum = 0;
        foreach (int value in rows[0])
        {
            sum += value;
            rows.RemoveAt(1);
        }

        return sum;
    }
}
