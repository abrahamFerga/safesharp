using System;
using System.Collections.Generic;

record struct Name(string Text);

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Name("a").Text);
    }
}
