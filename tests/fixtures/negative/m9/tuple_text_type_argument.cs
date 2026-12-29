using System;
using System.Collections.Generic;

static class Program
{
    static T? Nothing<T>() => default;

    static void Main()
    {
        Console.WriteLine(Nothing<(string, int)>().Item1);
    }
}
