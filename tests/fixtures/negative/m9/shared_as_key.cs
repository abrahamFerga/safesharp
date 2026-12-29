using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var counts = new Dictionary<Shared<string>, int>();
        Console.WriteLine(counts.Count);
        return 0;
    }
}
