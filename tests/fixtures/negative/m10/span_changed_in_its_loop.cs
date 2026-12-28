using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        foreach (int x in span)
        {
            span[0] = x;
        }
        return a[0];
    }
}
