using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static void Run(Action f) => f();

    static void Main()
    {
        var list = new List<Box> { new Box() };
        var first = list[0];
        Run(() => list.Clear());
        Console.WriteLine(first.Value);
    }
}
