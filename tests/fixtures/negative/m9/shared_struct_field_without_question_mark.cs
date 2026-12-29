using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var pair = new Pair();
        Console.WriteLine(pair.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}

struct Pair
{
    public Shared<Item> Item;
    public int Number;
}
