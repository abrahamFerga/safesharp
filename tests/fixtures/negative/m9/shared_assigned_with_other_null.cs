using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var a = new Shared<string?>(null);
        Shared<string> b = a;
        Console.WriteLine(b.Value.Length);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
