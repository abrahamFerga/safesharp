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
        var top = stack.Peek();
        var other = new Stack<Item>();
        other.TryPop(out top);
        return stack.Count;
    }
}
