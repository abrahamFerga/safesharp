using System;
using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        var l = new List<string> { "a" + 1 };
        return l[1].Length;
    }
}
