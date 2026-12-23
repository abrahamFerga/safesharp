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
        var next = queue.Peek();
        queue.Dequeue();
        return next.Value;
    }
}
