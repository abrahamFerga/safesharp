using System;
using SafeSharp;

struct Keep : IChange<int[]>
{
    public ReadOnlySpan<int> Kept;

    public void Change(ref int[] numbers) => Kept = numbers;
}

static class Program
{
    static int Main()
    {
        return 0;
    }
}
