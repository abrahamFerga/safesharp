using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a;
        {
            int[] inner = { 4 };
            span = inner;
        }
        return span[0];
    }
}
