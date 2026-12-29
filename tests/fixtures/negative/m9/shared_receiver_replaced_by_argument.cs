using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        var shared = new Shared<List<int>>(new List<int>() { 1, 2 });
        Console.WriteLine(shared.Value[Reset(ref shared)]);
    }

    static int Reset(ref Shared<List<int>> shared)
    {
        shared = new Shared<List<int>>(new List<int>());
        return 1;
    }
}

sealed class Item
{
    public int Number;
    public Item? Next;
    public List<int> Numbers = new List<int>();
}
