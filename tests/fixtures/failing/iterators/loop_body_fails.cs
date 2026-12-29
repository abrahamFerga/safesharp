using System;
using System.Collections.Generic;

// An index in the body of the loop, in the copy for the second 'yield return'.
internal static class Program
{
    private static IEnumerable<int> Indices()
    {
        yield return 1;
        yield return 2;
    }

    private static void Main()
    {
        var numbers = new int[] { 7, 8 };
        foreach (int index in Indices())
        {
            Console.WriteLine(numbers[index]);
        }
    }
}
