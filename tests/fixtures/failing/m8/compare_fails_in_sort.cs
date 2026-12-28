using System;
using System.Collections.Generic;

sealed class Item : IComparable<Item>
{
    public int Value;

    public int CompareTo(Item? other) => 10 / Value - 10 / other!.Value;
}

static class Program
{
    static void Main()
    {
        var items = new List<Item>();
        for (int i = 0; i < 30; i++)
        {
            items.Add(new Item { Value = i - 13 });
        }

        Console.WriteLine("before");
        items.Sort();
        Console.WriteLine("after");
    }
}
