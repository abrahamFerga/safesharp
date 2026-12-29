using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerator<int> Get()
    {
        yield return 1;
    }

    private static void Main()
    {
        Console.WriteLine();
    }
}
