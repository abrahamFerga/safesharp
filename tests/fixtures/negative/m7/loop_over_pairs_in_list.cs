using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var pairs = new List<KeyValuePair<int, int>>();
        foreach (var (key, value) in pairs)
        {
            Console.Write(key + value);
        }
    }
}
