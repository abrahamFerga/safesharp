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
        var kept = new List<Box>();
        list.Sort((a, b) => { kept.Add(a); return a.Value - b.Value; });
        Console.WriteLine(kept.Count);
    }
}
