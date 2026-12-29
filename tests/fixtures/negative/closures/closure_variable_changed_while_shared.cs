using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int n = 1;
        Func<int> f = () => n;
        n = 2;
        Console.WriteLine(f());
    }
}
