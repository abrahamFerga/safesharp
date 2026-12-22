using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Console.Write("before ");
        var list = new List<int>(8) { 1, 2 };
        Console.Write(list[2]);
    }
}
