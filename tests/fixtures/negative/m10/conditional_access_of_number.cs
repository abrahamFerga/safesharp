using System;
using System.Collections.Generic;

static class Program
{


    static void Main()
    {
        string? text = "a";
        int? length = text?.Length;
        Console.WriteLine(length == null);
    }
}
