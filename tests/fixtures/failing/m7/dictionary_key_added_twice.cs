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
        var ages = new Dictionary<int, int>();
        ages.Add(1, 10);
        ages[1] = 20;
        Console.Write(ages[1]);
        ages.Add(1, Next());
    }
}
