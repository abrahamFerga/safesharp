using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var ages = new Dictionary<int, int> { [1] = 10 };
        Console.Write(ages[1]);
        Console.Write(ages[2]);
    }
}
