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
        var list = new List<int> { 1, 2 };
        list[2] += Next();
    }
}
