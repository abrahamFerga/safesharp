using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Counter
{
    public int N;
    public IEnumerable<int> Count()
    {
        while (N < 3)
        {
            N++;
            yield return N;
        }
    }
}
internal static class Program
{

    private static void Main()
    {
        var c = new Counter();
        foreach (int x in c.Count())
        {
            c.N = 0;
        }
    }
}
