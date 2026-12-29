using System;
using System.Collections.Generic;

sealed class Item : IComparable<Item>
{
    public int Key;

    public Item(int key)
    {
        Key = key;
    }

    public int CompareTo(Item? other) => other == null ? 1 : Key.CompareTo(other.Key);
}

static class Program
{
    static void Main()
    {
        // The median of three is one of the largest every time, so the rest becomes a heap.
        int[] keys = { 41, 50, -1, 13, -1, -1, 12, -1, -1, 18, 20, 50, 25, 27, 29, 31, 33, 35, 37, 39, 40, 50, 23, 15, 22, -1, 24, 16, 26, 17, 28, 50, 30, -1, 32, 19, 34, 14, 36, 21, 38 };
        var items = new List<Item?>();
        for (int i = 0; i < keys.Length; i++)
        {
            items.Add(i % 10 == 1 ? null : new Item(keys[i]));
        }

        Console.WriteLine("before");
        items.Sort();
        Console.WriteLine("after");
    }
}
