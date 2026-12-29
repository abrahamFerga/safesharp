using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        Get(out var shared);
        Console.WriteLine(shared.Value.Number);
    }

    static void Get(out Shared<Item> shared)
    {
        shared = new Shared<Item>(new Item());
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
