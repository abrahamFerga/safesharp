using System;

static class Program
{
    static void Main()
    {
        double? d = null;
        Console.WriteLine((d, 1) == (-0.0, 1));
    }
}
