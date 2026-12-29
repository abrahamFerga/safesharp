using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        (a, span[0]) = (new int[1], 5);
        return a[0];
    }
}
