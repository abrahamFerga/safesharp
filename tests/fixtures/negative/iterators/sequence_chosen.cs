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

    private static void Main()
    {
        var list = new List<int>();
        foreach (int x in list.Count > 0 ? Items(list) : Items(list))
        {
            Console.WriteLine(x);
        }
    }
}
