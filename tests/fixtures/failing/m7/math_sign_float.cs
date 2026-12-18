using System;

static class Program
{
    static float Zero() => 0;

    static void Main()
    {
        float nan = Zero() / Zero();
        Console.Write(Math.Sign(-Zero()));
        Console.Write(Math.Sign(nan));
    }
}
