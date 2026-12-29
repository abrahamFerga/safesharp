using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var item = new Item();
        var shared = new Shared<Item>(item);
        item.Number = 1;
        Console.WriteLine(shared.Value.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
