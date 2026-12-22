using System;

static class Program
{
    static void Main()
    {
        Console.Write(Math.Clamp(5, 3, 3));
        Console.Write(Math.Clamp(5, 3, 2));
    }
}
