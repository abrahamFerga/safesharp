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
    static void Show(in Stack<Item> stack)
    {
        foreach (var item in stack)
        {
            Console.Write(item.Id);
            Console.Write(':');
            Console.Write(item.Value);
            Console.Write(' ');
        }

        Console.WriteLine(stack.Count);
    }

    static int Main()
    {
        var stack = new Stack<Item>();
        for (int i = 1; i <= 6; i++)
        {
            stack.Push(new Item(i));
        }

        Show(in stack);
        var top = stack.Pop();
        top.Value++;
        Console.WriteLine(top.Value);
        stack.Pop();
        Console.WriteLine(stack.Peek().Id);
        stack.Peek().Value = 7;
        stack.Push(top);
        Show(in stack);
        foreach (var item in stack)
        {
            item.Value += 100;
        }

        Show(in stack);
        stack.Clear();
        Show(in stack);
        stack.Push(new Item(7));
        int id = stack.Pop().Id;
        var small = new Stack<Item>(1);
        small.Push(new Item(8));
        small.Push(new Item(9));
        Show(in small);
        return id + small.Peek().Id;
    }
}
