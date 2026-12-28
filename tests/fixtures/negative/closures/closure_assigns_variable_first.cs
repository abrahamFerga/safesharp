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
        Box box;
        Action f = () => box = new Box();
        f();
        box = new Box();
        Console.WriteLine(box.Value);
    }
}
