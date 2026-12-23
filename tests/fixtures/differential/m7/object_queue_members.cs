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
    static void Show(in Queue<Item> queue)
    {
        foreach (var item in queue)
        {
            Console.Write(item.Id);
            Console.Write(':');
            Console.Write(item.Value);
            Console.Write(' ');
        }

        Console.WriteLine(queue.Count);
    }

    static int Main()
    {
        var queue = new Queue<Item>();
        for (int i = 1; i <= 4; i++)
        {
            queue.Enqueue(new Item(i));
        }

        // The elements continue at the start of the array, first without and then with a larger one.
        for (int i = 5; i <= 7; i++)
        {
            var first = queue.Dequeue();
            Console.Write(first.Id);
            Console.Write(' ');
            queue.Enqueue(new Item(i));
        }

        Show(in queue);
        queue.Enqueue(new Item(8));
        Show(in queue);
        queue.Peek().Value++;
        Console.WriteLine(queue.Peek().Value);
        foreach (var item in queue)
        {
            item.Value -= item.Id;
        }

        for (int i = 9; i <= 14; i++)
        {
            queue.Enqueue(queue.Dequeue());
            queue.Dequeue();
            queue.Enqueue(new Item(i));
            queue.Enqueue(new Item(i + 10));
        }

        Show(in queue);
        for (int i = 0; i < 8; i++)
        {
            queue.Enqueue(queue.Dequeue());
        }

        queue.Clear();
        Show(in queue);
        queue.Enqueue(new Item(30));
        queue.Enqueue(new Item(31));
        Show(in queue);
        return queue.Peek().Id;
    }
}
