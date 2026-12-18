using System;

static class Program
{
    static double Zero() => 0;

    static void Main()
    {
        double nan = Zero() / Zero();
        Console.Write(Math.Sign(-Zero()));
        Console.Write(Math.Sign(nan));
    }
}
