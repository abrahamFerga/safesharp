using System;

static class Program
{
    static short Minimum() => short.MinValue;

    static void Main()
    {
        Console.Write(Math.Abs(Minimum()));
    }
}
