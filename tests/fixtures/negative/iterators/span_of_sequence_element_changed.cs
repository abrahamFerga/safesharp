using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int[]> Arrays()
    {
        yield return new int[] { 1, 2 };
        yield return new int[] { 3, 4 };
    }

    private static void Main()
    {
        foreach (int[] array in Arrays())
        {
            Span<int> all = array;
            all[0] = 5;
            Console.WriteLine(all[0]);
        }
    }
}
