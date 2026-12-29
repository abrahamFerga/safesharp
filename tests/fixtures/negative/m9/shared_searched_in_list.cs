using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        var list = new List<Shared<Item>>();
        list.Add(shared);
        Console.WriteLine(list.Contains(shared));
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
