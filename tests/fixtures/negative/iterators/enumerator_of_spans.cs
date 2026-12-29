using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Windows
{
    private readonly int[] _numbers = new int[] { 1, 2, 3 };
    private int _start = -1;
    public ReadOnlySpan<int> Current => _numbers.AsSpan(_start, 2);
    public bool MoveNext() => ++_start < 2;
}

internal sealed class Numbers
{
    public Windows GetEnumerator() => new Windows();
}

internal static class Program
{
    private static void Main()
    {
        foreach (var window in new Numbers())
        {
            Console.WriteLine(window[0] + window[1]);
        }
    }
}
