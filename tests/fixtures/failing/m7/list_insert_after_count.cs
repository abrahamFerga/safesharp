using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<int> { 1, 2 };
        list.Insert(2, 3);
        Console.Write(list.Count);
        list.Insert(4, 5);
    }
}
