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
        var stack = new Stack<Item>();
        stack.Push(new Item(1));
        Item top = new Item(2);
        stack.TryPop(out top);
        return top.Value;
    }
}
