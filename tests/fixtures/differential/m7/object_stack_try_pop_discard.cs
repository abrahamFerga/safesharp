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
        for (int i = 1; i <= 4; i++)
        {
            stack.Push(new Item(i));
        }

        Console.WriteLine(stack.TryPop(out _));
        stack.TryPop(out _);
        if (!stack.TryPop(out var item))
        {
            return 1;
        }

        Console.WriteLine(item.Id);
        bool isGiven = stack.TryPop(out item);
        Console.WriteLine(isGiven);
        Console.WriteLine(item == null ? 0 : item.Id);
        isGiven = stack.TryPop(out item);
        Console.WriteLine(isGiven);
        Console.WriteLine(item == null);

        var map = new Dictionary<int, Item> { { 1, new Item(5) }, { 2, new Item(6) }, { 3, new Item(7) } };
        if (map.Remove(1, out var value) && map.Remove(3, out Item? other))
        {
            value.Value += other.Value;
            stack.Push(value);
            stack.Push(other);
        }

        Console.WriteLine(map.Remove(1, out value));
        Console.WriteLine(value == null);
        Console.WriteLine(map.Remove(2, out _));
        Console.WriteLine(map.Count);
        return stack.Peek().Id + stack.Count;
    }
}
