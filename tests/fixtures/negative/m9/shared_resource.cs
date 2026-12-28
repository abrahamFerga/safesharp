using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        using var file = new System.IO.StreamReader("x");
        var shared = new Shared<System.IO.StreamReader>(file);
        Console.WriteLine("x");
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
