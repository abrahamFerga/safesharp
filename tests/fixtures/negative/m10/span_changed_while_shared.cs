using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        ReadOnlySpan<int> shared = span;
        span[0] = 4;
        return shared[0];
    }
}
