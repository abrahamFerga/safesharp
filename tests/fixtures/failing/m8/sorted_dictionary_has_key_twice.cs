using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var map = new SortedDictionary<string, int>();
        map.Add("a", 1);
        map.Add("b", 1);
        Console.WriteLine(map.Count);
        map.Add("a", 2);
    }
}
