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
        Action clear = () => list.Clear();
        foreach (var box in list)
        {
            clear();
            Console.WriteLine(box.Value);
        }
    }
}
