using System;
using System.Collections.Generic;

static class Program
{
    static readonly int Zero = 0;
    static readonly int Value = 1 / Zero;

    static void Main()
    {
        Console.WriteLine(Value);
    }
}
