using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        var item = shared.Value;
        shared = new Shared<Item>(new Item());
        Console.WriteLine(item.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
