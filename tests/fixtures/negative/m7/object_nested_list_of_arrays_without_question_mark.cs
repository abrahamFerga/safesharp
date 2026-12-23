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
        var arrays = new List<int[]> { new int[1] };
        return arrays.Count + new int[1][].Length;
    }
}
