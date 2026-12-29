using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int[]> Same(List<int[]> list)
    {
        foreach (int[] array in list)
        {
            yield return array;
        }
    }

    private static void Main()
    {
        var list = new List<int[]> { new int[] { 1, 2 }, new int[] { 3, 4 } };
        ReadOnlySpan<int> last = default;
        foreach (int[] array in Same(list))
        {
            last = array;
        }

        Console.WriteLine(last[0]);
    }
}
