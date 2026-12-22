using System;
using System.Collections.Generic;

static class Program
{
    static int Next()
    {
        Console.Write("next ");
        return 1;
    }

    static void Main()
    {
        var ages = new Dictionary<int, int> { { 1, Next() }, { 1, Next() } };
        Console.Write(ages.Count);
    }
}
