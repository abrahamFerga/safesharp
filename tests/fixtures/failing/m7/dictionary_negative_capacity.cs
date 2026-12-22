using System;
using System.Collections.Generic;

static class Program
{
    static int Negative() => -1;

    static void Main()
    {
        var ages = new Dictionary<int, int>(Negative());
        Console.Write(ages.Count);
    }
}
