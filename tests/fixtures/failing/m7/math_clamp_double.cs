using System;

static class Program
{
    static double Zero() => 0;

    static void Main()
    {
        double nan = Zero() / Zero();
        Console.Write(Math.Clamp(5, nan, 2) == 2);
        Console.Write(Math.Clamp(nan, 3, 2) > 0);
    }
}
