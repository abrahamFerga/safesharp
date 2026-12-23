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
        foreach (var item in queue)
        {
            queue.Enqueue(new Item(item.Id + 1));
        }

        return queue.Count;
    }
}
