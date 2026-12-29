using System;

static class Program
{
    static (int, int) Pair() { Console.WriteLine("late"); return (1, 2); }

    static void Main()
    {
        int z = 0;
        Console.WriteLine("start");
        var ((a, b), c) = (Pair(), 1 / z);
        Console.WriteLine(a + b + c);
    }
}
