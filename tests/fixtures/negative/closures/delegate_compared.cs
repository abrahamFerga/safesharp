using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Action f = () => { };
        Console.WriteLine(f == null);
    }
}
