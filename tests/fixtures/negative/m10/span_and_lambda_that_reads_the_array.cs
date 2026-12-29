using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        Func<int> first = () => a[0];
        span[0] = 5;
        return first();
    }
}
