using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<int> { 1, 2 };
        var other = list;
        other.Add(3);
        Console.Write(list.Count);
    }
}
