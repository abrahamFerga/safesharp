using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> One()
    {
        yield return 1;
    }

    private static void Main()
    {
        ReadOnlySpan<int> last = default;
        foreach (int x in One())
        {
            foreach (int number in last)
            {
                Console.WriteLine(number);
            }

            var numbers = new int[] { x };
            last = numbers;
        }
    }
}
