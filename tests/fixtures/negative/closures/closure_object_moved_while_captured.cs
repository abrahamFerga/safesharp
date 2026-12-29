using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static void Take(Box box) => Console.WriteLine(box.Value);

    static void Main()
    {
        var box = new Box();
        Func<int> f = () => box.Value;
        Take(box);
        Console.WriteLine(f());
    }
}
