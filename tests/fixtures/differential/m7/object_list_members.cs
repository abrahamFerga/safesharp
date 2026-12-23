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
    static void Show(in List<Item> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            Console.Write(list[i].Id);
            Console.Write(':');
            Console.Write(list[i].Value);
            Console.Write(' ');
        }

        Console.WriteLine(list.Capacity);
    }

    static int Main()
    {
        var list = new List<Item>();
        Show(in list);
        for (int i = 1; i <= 5; i++)
        {
            list.Add(new Item(i));
        }

        Show(in list);
        list.Insert(0, new Item(6));
        list.Insert(3, new Item(7));
        list.Insert(list.Count, new Item(8));
        list.Insert(4, new Item(9));
        Show(in list);
        list[2] = new Item(10);
        list[list.Count - 1] = new Item(11);
        list[1].Value = 5;
        list[1].Value++;
        Show(in list);
        list.RemoveAt(0);
        list.RemoveAt(3);
        list.RemoveAt(list.Count - 1);
        Show(in list);
        list.Reverse();
        Show(in list);
        list.RemoveRange(1, 3);
        list.RemoveRange(1, 0);
        Show(in list);
        list.TrimExcess();
        Show(in list);
        Console.WriteLine(list.EnsureCapacity(10));
        list.Capacity = 3;
        list.Add(new Item(12));
        Show(in list);
        list.Reverse();
        Show(in list);
        list.Clear();
        Show(in list);
        list.Add(new Item(13));
        Show(in list);

        var filled = new List<Item>(2) { new Item(14), new Item(15), new Item(16) };
        int sum = 0;
        foreach (var item in filled)
        {
            sum += item.Value;
        }

        foreach (Item item in filled)
        {
            item.Value -= item.Id;
        }

        Show(in filled);
        list = filled;
        Show(in list);
        return (sum + list[0].Id) % 100;
    }
}
