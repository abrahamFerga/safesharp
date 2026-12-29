using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static void Main()
    {
        var list = new List<Box> { new Box(), new Box() };
        list.Sort((a, b) => a.Value++ - b.Value);
        Console.WriteLine(list.Count);
    }
}
