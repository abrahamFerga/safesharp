using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<Item>(new Item());
        Set(ref shared.Value.Number);
        Console.WriteLine(shared.Value.Number);
    }

    static void Set(ref int number)
    {
        number = 1;
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
