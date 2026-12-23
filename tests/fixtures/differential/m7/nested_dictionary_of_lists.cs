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
    static void Group(ref Dictionary<int, List<Item>> groups, Item item)
    {
        int key = item.Id % 3;
        if (!groups.ContainsKey(key))
        {
            groups.Add(key, new List<Item>());
        }

        groups[key].Add(item);
    }

    static int Main()
    {
        var groups = new Dictionary<int, List<Item>>();
        for (int i = 0; i < 8; i++)
        {
            Group(ref groups, new Item(i));
        }

        foreach (var (key, items) in groups)
        {
            foreach (var item in items)
            {
                item.Value += key;
            }

            Console.WriteLine(items.Count);
        }

        Console.WriteLine(groups[1][2].Value);
        if (groups.Remove(2, out var taken))
        {
            taken.Add(new Item(20));
            groups[7] = taken;
        }

        Console.WriteLine(groups[7][2].Value);
        groups[0].Clear();
        int sum = 0;
        foreach (var items in groups.Values)
        {
            foreach (var item in items)
            {
                sum += item.Value;
            }
        }

        Console.WriteLine(sum);
        return groups.Count;
    }
}
