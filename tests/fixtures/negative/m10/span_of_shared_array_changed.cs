using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var numbers = new Shared<int[]>(new int[] { 1, 2 });
        Span<int> span = numbers.Value;
        span[0] = 3;
        return numbers.Value[0];
    }
}
