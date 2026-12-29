using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static void Take(Box box) => Console.WriteLine(box.Value);

    static void Twice(Action f)
    {
        f();
        f();
    }

    static void Main()
    {
        var box = new Box();
        Twice(() => Take(box));
    }
}
