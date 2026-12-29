using System;
using System.Collections.Generic;

record struct Size(int Width, int Height)
{
    public readonly int Width => 5;
}

static class Program
{
    static void Main()
    {
        var (a, b) = new Size(1, 2);
        Console.WriteLine(a + b);
    }
}
