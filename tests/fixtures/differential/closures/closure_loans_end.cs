using System;
using System.Collections.Generic;

sealed class Item
{
    public int Value;

    public Item(int value)
    {
        Value = value;
    }
}

static class Program
{
    static void Take(Item item) => Console.WriteLine(item.Value);

    static void Run(Action action) => action();

    static void RunTwice(Action action)
    {
        Run(action);
        action();
    }

    static void Main()
    {
        // Two delegates can share a variable, and it can be read meanwhile.
        int n = 1;
        Func<int> plusOne = () => n + 1;
        Func<int> plusTwo = () => n + 2;
        Console.WriteLine(n + plusOne() + plusTwo());

        // After the last use, the variable can be changed, by another delegate as well.
        n = 5;
        Action increase = () => n++;
        increase();
        Action decrease = () => n -= 2;
        decrease();
        Console.WriteLine(n);
        RunTwice(() => n *= 10);
        Console.WriteLine(n);

        // A delegate in a lambda is borrowed from there, and is free again afterwards.
        Action one = () => n++;
        Action both = () => { one(); one(); };
        both();
        one();
        Console.WriteLine(n);

        // An object can move away when no delegate needs it any more.
        var item = new Item(7);
        Func<int> look = () => item.Value;
        Console.WriteLine(look());
        Take(item);
        item = new Item(8);
        Run(() => item.Value++);
        Take(item);

        // A lambda owns what is created in it and what it gets.
        var list = new List<Item>();
        Action<Item> add = i => list.Add(i);
        add(new Item(1));
        add(new Item(2));
        Console.WriteLine(list.Count);
    }
}
