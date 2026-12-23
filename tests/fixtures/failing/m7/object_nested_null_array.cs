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
        var jagged = new int[]?[2];
        jagged[0] = new int[] { 4 };
        Console.WriteLine(jagged[0]![0]);
        return jagged[1]![0];
    }
}
