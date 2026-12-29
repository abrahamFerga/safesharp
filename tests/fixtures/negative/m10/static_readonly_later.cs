using System;
using System.Collections.Generic;

static class Program
{
    static readonly int First = Second + 1;
    static readonly int Second = 1;

    static void Main()
    {
        Console.WriteLine(First);
    }
}
