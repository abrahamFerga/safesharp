using System;
using System.Collections.Generic;

delegate int Outer(Func<int> f);

static class Program
{
    static void Main()
    {
        Console.WriteLine(1);
    }
}
