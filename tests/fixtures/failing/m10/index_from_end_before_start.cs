using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        string text = "ab";
        Console.WriteLine(text[^Get(2)]);
        Console.WriteLine(text[^Get(3)]);
    }
}
