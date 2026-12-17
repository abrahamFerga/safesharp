using System;

static class Program
{
    static int Main()
    {
        for (int i = 3; ; i--) Console.WriteLine($"{i}: {12 / i}");
    }
}
