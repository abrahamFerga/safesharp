using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a;
        a[0] = 2;
        return span[0];
    }
}
