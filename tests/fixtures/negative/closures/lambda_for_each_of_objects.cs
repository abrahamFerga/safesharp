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
        var list = new List<Box> { new Box() };
        list.ForEach(b => Console.WriteLine(b.Value));
    }
}
