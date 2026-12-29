using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int? x = null;
        int? zero = 0;
        Console.WriteLine((x / zero).HasValue);
        x = 1;
        Console.WriteLine((x / zero).HasValue);
    }
}
