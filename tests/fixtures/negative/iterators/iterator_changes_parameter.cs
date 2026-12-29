using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static IEnumerable<int> Fill(List<int> list)
    {
        list.Add(1);
        yield return 1;
    }

    private static void Main()
    {
        var list = new List<int>();
        foreach (int x in Fill(list))
        {
            Console.WriteLine(x);
        }
    }
}
