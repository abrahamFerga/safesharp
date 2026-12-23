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
    static void Show(in Dictionary<int, Item> map)
    {
        foreach (var (key, value) in map)
        {
            Console.Write(key);
            Console.Write('=');
            Console.Write(value.Id);
            Console.Write(':');
            Console.Write(value.Value);
            Console.Write(' ');
        }

        Console.WriteLine(map.Count);
    }

    static int Main()
    {
        var map = new Dictionary<int, Item> { { 3, new Item(1) }, { 1, new Item(2) }, { 2, new Item(3) } };
        Show(in map);
        map[1].Value++;
        map[1] = new Item(4);
        map[7] = new Item(5);
        Show(in map);
        Console.WriteLine(map.TryAdd(3, new Item(6)));
        Console.WriteLine(map.TryAdd(4, new Item(7)));
        map.Add(5, new Item(8));
        Show(in map);
        Console.WriteLine(map.Remove(1));
        Console.WriteLine(map.Remove(1));
        Console.WriteLine(map.Remove(7));
        Console.WriteLine(map.ContainsKey(7));
        map.Add(9, new Item(9));
        map.Add(10, new Item(10));
        map.Add(11, new Item(11));
        Show(in map);
        foreach (var value in map.Values)
        {
            value.Value -= value.Id;
        }

        foreach (var (key, value) in map)
        {
            value.Value += key;
        }

        foreach (var (_, value) in map)
        {
            value.Value++;
        }

        int keys = 0;
        foreach (var key in map.Keys)
        {
            keys += key * map[key].Id;
        }

        Show(in map);
        map.Clear();
        Show(in map);
        map[8] = new Item(12);
        Show(in map);

        var filled = new Dictionary<char, Item>(1) { ['a'] = new Item(13), ['b'] = new Item(14), ['a'] = new Item(15) };
        foreach (var (key, value) in filled)
        {
            Console.Write(key);
            Console.Write(value.Id);
        }

        Console.WriteLine();
        return (keys + map[8].Id) % 100;
    }
}
