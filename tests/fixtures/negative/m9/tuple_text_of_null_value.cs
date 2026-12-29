using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        (string, int)? pair = null;
        Console.WriteLine(pair.GetValueOrDefault().Item1);
    }
}
