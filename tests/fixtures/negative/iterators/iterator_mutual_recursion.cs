using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> A(int n)
    {
        foreach (int x in B(n))
        {
            yield return x;
        }
    }
    private static IEnumerable<int> B(int n)
    {
        foreach (int x in A(n))
        {
            yield return x;
        }
    }

    private static void Main()
    {
        foreach (int x in A(1))
        {
            Console.WriteLine(x);
        }
    }
}
