using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static int Call(Func<int> f) => f();

    static void Main()
    {
        var box = new Box();
        box.Value = Call(() => { box = new Box(); return 1; });
        Console.WriteLine(box.Value);
    }
}
