using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<List<int>>(new List<int>() { 1, 2 });
        foreach (var number in shared.Value)
        {
            shared = new Shared<List<int>>(new List<int>());
            Console.WriteLine(number);
        }
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
