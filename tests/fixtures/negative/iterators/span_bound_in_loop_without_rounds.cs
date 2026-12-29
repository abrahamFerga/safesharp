using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> None()
    {
        yield break;
    }

    private static void Main()
    {
        var numbers = new int[] { 1, 2 };
        ReadOnlySpan<int> found = default;
        foreach (int x in None())
        {
            found = numbers.AsSpan(x);
        }

        numbers[0] = 5;
        Console.WriteLine(found.Length + found[0]);
    }
}
