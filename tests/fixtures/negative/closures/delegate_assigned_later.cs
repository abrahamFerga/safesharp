using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Func<int> f = () => 1;
        f = () => 2;
        Console.WriteLine(f());
    }
}
