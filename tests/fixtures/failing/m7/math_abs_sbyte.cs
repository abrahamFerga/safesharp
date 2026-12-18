using System;

static class Program
{
    static sbyte Minimum() => sbyte.MinValue;

    static void Main()
    {
        Console.Write(Math.Abs(Minimum()));
    }
}
