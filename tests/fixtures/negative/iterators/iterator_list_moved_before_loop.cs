using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> Items(List<int> list)
    {
        foreach (int x in list)
        {
            yield return x;
        }
    }
    private static void Take(List<int> list)
    {
    }

    private static void Main()
    {
        var list = new List<int> { 1 };
        IEnumerable<int> items = Items(list);
        Take(list);
        foreach (int x in items)
        {
            Console.WriteLine(x);
        }
    }
}
