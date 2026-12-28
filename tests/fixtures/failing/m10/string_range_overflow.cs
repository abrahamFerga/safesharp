using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        string text = "abcd";
        Console.WriteLine(text[^Get(1)..]);
        Console.WriteLine(text[^Get(int.MinValue)..Get(int.MaxValue)]);
    }
}
