using System;
using System.Collections.Generic;

sealed record Size(int Width);

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Size(1).Width);
    }
}
