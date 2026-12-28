using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        int[] numbers = [1, 2];
        Console.WriteLine(numbers[^Get(2)]);
        Console.WriteLine(numbers[^Get(0)]);
    }
}
