using System;
using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var d = new Dictionary<string, int> { ["a" + 1] = 1 };
        return d["a2"];
    }
}
