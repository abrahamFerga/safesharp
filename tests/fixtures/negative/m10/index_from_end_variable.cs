using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Index last = ^1;
        Console.WriteLine(new int[] { 1 }[last]);
    }
}
