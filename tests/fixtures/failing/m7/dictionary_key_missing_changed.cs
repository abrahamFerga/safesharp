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
        ages[1] = Next();
        ages[2] += Next();
    }
}
