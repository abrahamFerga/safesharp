using System;

static class Program
{
    static long Minimum() => long.MinValue;

    static void Main()
    {
        Console.Write(Math.Abs(Minimum()));
    }
}
