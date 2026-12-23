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
    static int Main()
    {
        var queue = new Queue<Item>();
        queue.Enqueue(new Item(1));
        queue.Enqueue(new Item(2));
        var done = new Stack<Item>();
        int sum = 0;
        while (queue.TryDequeue(out var item))
        {
            sum += item.Value;
            Console.Write(item.Id);
            Console.Write(' ');
            if (item.Id < 10)
            {
                queue.Enqueue(new Item(item.Id * 5));
            }

            if (item.Id == 2)
            {
                continue;
            }

            done.Push(item);
        }

        Console.WriteLine(sum);
        for (int i = 0; i < 2 && done.TryPop(out Item? last); i++)
        {
            Console.Write(last.Id);
            Console.Write(' ');
        }

        Console.WriteLine(done.Count);
        return done.TryPop(out var first) ? first.Id : 0;
    }
}
