using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var map = new Dictionary<int, int> { [1] = 2 };
        foreach ((int key, int value) in map)
        {
            Console.Write(key + value);
        }
    }
}
