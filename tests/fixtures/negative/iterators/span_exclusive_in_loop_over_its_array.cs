using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> Items(int[] numbers)
    {
        foreach (int number in numbers)
        {
            yield return number;
        }
    }

    private static void Main()
    {
        var numbers = new int[] { 1, 2 };
        foreach (int number in Items(numbers))
        {
            Span<int> all = numbers;
            all[1] = number + 1;
        }
    }
}
