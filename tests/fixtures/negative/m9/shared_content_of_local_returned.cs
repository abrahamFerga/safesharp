using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        Console.WriteLine(Make().Number);
    }

    static Item Make()
    {
        var shared = new Shared<Item>(new Item());
        return shared.Value;
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
