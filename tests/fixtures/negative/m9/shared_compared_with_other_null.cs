using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var a = new Shared<string?>(null);
        var b = new Shared<string>("b");
        Console.WriteLine(a == b);
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
