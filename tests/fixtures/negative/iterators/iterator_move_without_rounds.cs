using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Box
{
    public int Value = 1;
}

internal static class Program
{
    private static IEnumerable<int> Rounds()
    {
        yield break;
    }

    private static void Take(Box box) => Console.WriteLine(box.Value);

    private static void Main()
    {
        var box = new Box();
        foreach (int x in Rounds())
        {
            Take(box);
        }
    }
}
