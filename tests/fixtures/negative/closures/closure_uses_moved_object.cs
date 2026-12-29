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
        Take(box);
        Func<int> f = () => box.Value;
        Console.WriteLine(f());
    }
}
