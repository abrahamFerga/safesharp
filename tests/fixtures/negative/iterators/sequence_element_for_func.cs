using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Box
{
    public int Value;
}

internal static class Program
{
    private static IEnumerable<T> Where<T>(IEnumerable<T> items, Func<T, bool> test)
    {
        foreach (var item in items)
        {
            if (test(item))
            {
                yield return item;
            }
        }
    }

    private static void Main()
    {
        var boxes = new List<Box> { new Box { Value = 1 } };
        foreach (var box in Where(boxes, b => b.Value > 0))
        {
            Console.WriteLine(box.Value);
        }
    }
}
