using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        shared.Value.Numbers.Add(1);
        Console.WriteLine(shared.Value.Numbers.Count);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
