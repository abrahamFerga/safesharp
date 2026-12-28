using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int? x = null;
        Console.WriteLine("before");
        Console.WriteLine(x.Value);
    }
}
