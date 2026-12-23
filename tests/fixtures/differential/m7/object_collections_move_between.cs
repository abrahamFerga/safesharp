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
    static Item Next(ref Queue<Item> queue) => queue.Dequeue();

    static void Append(ref List<Item> list, Item item) => list.Add(item);

    static int Main()
    {
        var queue = new Queue<Item>();
        var stack = new Stack<Item>();
        var list = new List<Item>();
        var map = new Dictionary<int, Item>();
        for (int i = 1; i <= 8; i++)
        {
            queue.Enqueue(new Item(i));
        }

        while (queue.Count > 5)
        {
            stack.Push(queue.Dequeue());
        }

        list.Add(stack.Pop());
        Append(ref list, stack.Pop());
        list.Add(Next(ref queue));
        list[0] = queue.Dequeue();
        list.Insert(1, stack.Pop());
        map.Add(1, queue.Dequeue());
        map[2] = Next(ref queue);
        map[2] = queue.Dequeue();
        foreach (var item in list)
        {
            Console.Write(item.Id);
            Console.Write(' ');
        }

        Console.WriteLine();
        foreach (var value in map.Values)
        {
            Console.Write(value.Id);
            Console.Write(' ');
        }

        Console.WriteLine();
        return queue.Count + stack.Count;
    }
}
