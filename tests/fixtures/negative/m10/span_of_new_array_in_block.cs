using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        if (span.Length == 3)
        {
            span = new int[2];
        }
        return span[0];
    }
}
