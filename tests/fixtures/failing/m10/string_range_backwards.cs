using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        string text = "abcd";
        Console.WriteLine(text[Get(1)..Get(3)]);
        Console.WriteLine(text[Get(3)..Get(1)]);
    }
}
