using System;
using System.Collections.Generic;

static class Program
{
    static int Get(int value) => value;

    static void Main()
    {
        int[] numbers = [1, 2, 3];
        Console.WriteLine(numbers is [1, .., 3]);
        int[]? none = Get(1) == 1 ? null : numbers;
        Console.WriteLine(none is [1, ..]);
        Console.WriteLine(none!.Length);
    }
}
