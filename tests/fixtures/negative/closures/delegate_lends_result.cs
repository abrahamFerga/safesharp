using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

sealed class Holder
{
    private Box _box = new Box();

    public Box Get() => _box;
}

static class Program
{
    static void Main()
    {
        var h = new Holder();
        Func<Box> f = h.Get;
        Console.WriteLine(f().Value);
    }
}
