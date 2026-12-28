using System;
using System.Collections.Generic;

sealed class Box
{
    private int _value;

    public int Get() => _value;
}

static class Program
{
    static void Main()
    {
        var box = new Box();
        Func<int> f = box.Get;
        var other = box;
        Console.WriteLine(f() + other.Get());
    }
}
