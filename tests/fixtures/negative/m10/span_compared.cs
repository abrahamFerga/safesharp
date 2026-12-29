using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a;
        return span == span ? 0 : 1;
    }
}
