using System;
using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var d = new Dictionary<string, string> { ["a" + 1] = "x" };
        d.Add("a1", "y");
        return 0;
    }
}
