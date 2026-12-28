using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int a, b;
        var pair = (a, b) = (1, 2);
        Console.WriteLine(pair.a + a + b);
    }
}
