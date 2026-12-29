using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<string>();
        for (int i = 0; i < 40; i++)
        {
            list.Add($"{i}");
        }

        Console.WriteLine("start");
        list.Sort((a, b) => -1);
        Console.WriteLine("not reached");
    }
}
