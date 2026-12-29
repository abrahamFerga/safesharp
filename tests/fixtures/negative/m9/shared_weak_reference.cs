using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var weak = new WeakReference<Item>(new Item());
        Console.WriteLine(weak.TryGetTarget(out _));
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
