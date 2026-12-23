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
        var arrays = new List<int[]> { new int[] { 4 } };
        Console.WriteLine(arrays[0][0]);
        return arrays[0][1];
    }
}
