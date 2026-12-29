using System;
using System.Collections.Generic;

static class Program
{
    static Func<int> Make(int n) => () => n;

    static void Main()
    {
        Console.WriteLine(1);
    }
}
