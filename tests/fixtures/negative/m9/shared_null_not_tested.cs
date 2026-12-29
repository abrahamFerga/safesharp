using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        Shared<Item>? none = null;
        Console.WriteLine(none.Value.Number);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
