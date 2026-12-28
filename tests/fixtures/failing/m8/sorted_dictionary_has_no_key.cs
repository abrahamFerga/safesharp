using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var map = new SortedDictionary<int, string> { [1] = "a", [3] = "b" };
        Console.WriteLine(map[3]);
        Console.WriteLine(map[2]);
    }
}
