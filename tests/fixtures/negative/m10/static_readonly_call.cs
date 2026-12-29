using System;
using System.Collections.Generic;

static class Program
{
    static readonly int Value = Make();

    static int Make()
    {
        Console.WriteLine("made");
        return 1;
    }

    static void Main()
    {
        Console.WriteLine(Value);
    }
}
