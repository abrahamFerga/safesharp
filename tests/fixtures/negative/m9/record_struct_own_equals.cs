using System;
using System.Collections.Generic;

record struct Size(int Width)
{
    public readonly bool Equals(Size other) => true;
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Size(1).Equals(new Size(2)));
    }
}
