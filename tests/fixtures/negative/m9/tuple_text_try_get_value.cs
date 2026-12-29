using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var map = new Dictionary<int, (string, int)>();
        if (!map.TryGetValue(1, out var pair))
        {
            Console.WriteLine(pair.Item1);
        }
    }
}
