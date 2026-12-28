using System;
using System.Collections.Generic;

sealed class Item
{
    public int Value;

    public Item(int value)
    {
        Value = value;
    }
}

static class Program
{
    static void Main()
    {
        var list = new List<Item> { new Item(3), new Item(1), new Item(0), new Item(2) };
        int seen = 0;

        // It stops after an element was taken out and before the others moved up.
        list.RemoveAll(i =>
        {
            seen++;
            Console.WriteLine(seen);
            return 6 / i.Value == 2;
        });
        Console.WriteLine("not reached");
    }
}
