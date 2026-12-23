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
    static bool ReplaceFirst(ref List<Item> list, int id)
    {
        int index = 0;
        foreach (var item in list)
        {
            if (item.Id == id)
            {
                list[index] = new Item(id + 100);
                return true;
            }

            index++;
        }

        return false;
    }

    static int Main()
    {
        var list = new List<Item> { new Item(1), new Item(2), new Item(3) };
        foreach (var item in list)
        {
            item.Value++;
            if (item.Id == 2)
            {
                list.Add(new Item(4));
                break;
            }
        }

        Console.WriteLine(list.Count);
        Console.WriteLine(ReplaceFirst(ref list, 3));
        Console.WriteLine(ReplaceFirst(ref list, 3));
        var queue = new Queue<Item>();
        queue.Enqueue(new Item(5));
        foreach (var item in queue)
        {
            if (item.Value == 50)
            {
                queue.Clear();
                break;
            }
        }

        foreach (var item in list)
        {
            Console.WriteLine(item.Value);
        }

        return queue.Count;
    }
}
