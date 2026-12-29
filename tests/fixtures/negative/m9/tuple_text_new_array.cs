using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var pairs = new (string, int)[3];
        Console.WriteLine(pairs[0].Item1);
    }
}
