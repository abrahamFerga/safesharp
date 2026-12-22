using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var map = new Dictionary<int, int> { [1] = 2 };
        foreach (var (key, value) in map)
        {
            map[key] = value + 1;
        }
    }
}
