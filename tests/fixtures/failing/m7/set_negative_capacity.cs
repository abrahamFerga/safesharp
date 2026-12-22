using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var seen = new HashSet<int>(-1);
        Console.Write(seen.Count);
    }
}
