using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Console.Write("before ");
        var list = new List<long>(int.MaxValue);
        Console.Write(list.Count);
    }
}
