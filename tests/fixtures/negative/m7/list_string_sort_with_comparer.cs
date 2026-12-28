using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var names = new List<string> { "b", "a" };
        names.Sort(StringComparer.OrdinalIgnoreCase);
        Console.WriteLine(names[0]);
    }
}
