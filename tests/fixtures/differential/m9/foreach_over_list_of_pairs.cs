using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var l = new List<KeyValuePair<int, int>> { new KeyValuePair<int, int>(1, 2), new KeyValuePair<int, int>(3, 4) }; foreach (var (k, v) in l) { Console.WriteLine(k * 10 + v); }
        var m = new List<KeyValuePair<int, (int, int)>> { new KeyValuePair<int, (int, int)>(5, (1, 2)) }; foreach (var (k, (v, w)) in m) { Console.WriteLine($"{k}{v}{w}"); }
    }
}
