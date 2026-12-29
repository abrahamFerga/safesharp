using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var numbers = new Shared<int[]>(new int[] { 1, 2 });
        ReadOnlySpan<int> span = numbers.Value;
        numbers = new Shared<int[]>(new int[3]);
        return span.Length;
    }
}
