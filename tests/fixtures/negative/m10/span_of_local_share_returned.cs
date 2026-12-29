using System;
using SafeSharp;

static class Program
{
    static ReadOnlySpan<int> Part(Shared<int[]> numbers) => numbers.Value.AsSpan(1);

    static int Main()
    {
        return Part(new Shared<int[]>(new int[] { 1, 2 }))[0];
    }
}
