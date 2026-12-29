using System;
using System.Collections.Generic;

record struct Size(int Width);

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Size(1).GetHashCode());
    }
}
