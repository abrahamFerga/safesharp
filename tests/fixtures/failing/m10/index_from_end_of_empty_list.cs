using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        List<int> list = [];
        Console.WriteLine(list.Count);
        Console.WriteLine(list[^1]);
    }
}
