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
    static int Count(in List<Item?> list)
    {
        int count = 0;
        foreach (var item in list)
        {
            count += item == null ? 0 : item.Value;
        }

        return count;
    }

    static int Main()
    {
        var list = new List<Item?> { null, new Item(1), null };
        list.Add(new Item(2));
        list.Add(null);
        Console.WriteLine(Count(in list));
        list[0] = new Item(3);
        list[1] = null;
        list.Insert(2, null);
        list.RemoveAt(3);
        list.Reverse();
        foreach (var item in list)
        {
            if (item == null)
            {
                Console.Write('-');
            }
            else
            {
                item.Value++;
                Console.Write(item.Id);
            }
        }

        Console.WriteLine();
        list[4]!.Value *= 2;
        var first = list[4];
        if (first != null)
        {
            Console.WriteLine(first.Value);
        }

        bool isNull = list[0] == null;
        Console.WriteLine(isNull);
        var stack = new Stack<Item?>();
        stack.Push(null);
        stack.Push(new Item(4));
        var top = stack.Pop();
        Console.WriteLine(top == null ? 0 : top.Id);
        Console.WriteLine(stack.Pop() == null);
        var map = new Dictionary<int, Item?> { { 1, null }, { 2, new Item(5) } };
        map[1] = map.Count == 2 ? new Item(6) : null;
        map[2] = null;
        foreach (var value in map.Values)
        {
            Console.Write(value == null ? 0 : value.Id);
        }

        Console.WriteLine();
        return Count(in list);
    }
}
