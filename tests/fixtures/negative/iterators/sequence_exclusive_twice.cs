using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Counter
{
    private int _count;
    public IEnumerable<int> Up(int times)
    {
        for (int i = 0; i < times; i++)
        {
            yield return ++_count;
        }
    }
}

internal static class Program
{
    private static IEnumerable<int> Products(IEnumerable<int> numbers)
    {
        foreach (int a in numbers)
        {
            foreach (int b in numbers)
            {
                yield return a * b;
            }
        }
    }

    private static void Main()
    {
        var counter = new Counter();
        foreach (int product in Products(counter.Up(3)))
        {
            Console.WriteLine(product);
        }
    }
}
