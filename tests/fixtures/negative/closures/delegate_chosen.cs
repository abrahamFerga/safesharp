using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        bool b = Console.Read() < 0;
        Func<int> f = b ? () => 1 : () => 2;
        Console.WriteLine(f());
    }
}
