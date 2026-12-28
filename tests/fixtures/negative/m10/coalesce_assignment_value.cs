using System;
using System.Collections.Generic;

static class Program
{


    static void Main()
    {
        string? text = null;
        string other = text ??= "a";
        Console.WriteLine(other);
    }
}
