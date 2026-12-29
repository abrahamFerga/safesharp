using System;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> Limited(IEnumerable<int> numbers, int limit)
    {
        foreach (int number in numbers)
        {
            if (number > limit)
            {
                throw new InvalidOperationException($"{number} is too much");
            }

            yield return number;
        }
    }

    private static void Main()
    {
        foreach (int number in Limited(new List<int> { 1, 2, 30, 4 }, 10))
        {
            Console.WriteLine(number);
        }
    }
}
