using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        var item = shared.Value;
        Console.WriteLine(Add(in item, Reset(ref shared)));
    }

    static int Add(in Item item, int number) => item.Number + number;

    static int Reset(ref Shared<Item> shared)
    {
        shared = new Shared<Item>(new Item());
        return 1;
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
