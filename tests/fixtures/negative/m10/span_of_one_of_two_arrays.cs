using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        int[] b = { 4 };
        ReadOnlySpan<int> span = a.Length > b.Length ? a : b;
        b[0] = 5;
        return span[0] + a[0];
    }
}
