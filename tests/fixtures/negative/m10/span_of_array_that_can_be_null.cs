using System;

static class Program
{
    static int First(int[]? a) { ReadOnlySpan<int> span = a; return span.Length; }

    static int Main()
    {
        return First(new int[] { 1 });
    }
}
