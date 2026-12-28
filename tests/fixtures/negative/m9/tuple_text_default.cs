using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        (string, int) pair = default;
        Console.WriteLine(pair.Item1);
    }
}
