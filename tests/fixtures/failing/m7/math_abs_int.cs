using System;

static class Program
{
    static int Minimum() => int.MinValue;

    static void Main()
    {
        Console.Write(Math.Abs(Minimum()));
    }
}
