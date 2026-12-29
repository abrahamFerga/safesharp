using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static List<int>? Find() => null;

    private static void Main()
    {
        IEnumerable<int> numbers = Find()!;
        Console.WriteLine("before the loop");
        foreach (int number in numbers)
        {
            Console.WriteLine(number);
        }
    }
}
