using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Numbers
{
    private readonly List<int> _numbers = new List<int> { 1, 2, 3 };
    private int _sum;
    private IEnumerable<int> Odd()
    {
        foreach (int number in _numbers)
        {
            if (number % 2 != 0)
            {
                yield return number;
            }
        }
    }

    public int Add()
    {
        foreach (int number in Odd())
        {
            _sum += number;
        }

        return _sum;
    }
}

internal static class Program
{
    private static void Main() => Console.WriteLine(new Numbers().Add());
}
