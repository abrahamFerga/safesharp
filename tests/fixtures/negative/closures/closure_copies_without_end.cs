using System;
using System.Collections.Generic;

static class Program
{
    static int Grow(Func<int, int> f, int n) => n == 0 ? f(1) : Grow(x => f(x) + 1, n - 1);

    static void Main()
    {
        Console.WriteLine(Grow(x => x, 3));
    }
}
