using System;
using System.Collections.Generic;

sealed class Item : IComparable<Item>
{
    public int Value;

    public int CompareTo(Item? other)
    {
        if (Value + other!.Value > 40)
        {
            throw new ArgumentException($"{Value} and {other.Value}");
        }

        return Value.CompareTo(other.Value);
    }
}

static class Program
{
    static void Main()
    {
        var items = new List<Item>();
        for (int i = 0; i < 30; i++)
        {
            items.Add(new Item { Value = i * 7 % 30 });
        }

        Console.WriteLine("before");
        items.Sort();
        Console.WriteLine("after");
    }
}
