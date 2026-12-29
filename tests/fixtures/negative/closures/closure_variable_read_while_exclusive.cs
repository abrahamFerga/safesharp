using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int n = 1;
        Action f = () => n++;
        Console.WriteLine(n);
        f();
    }
}
