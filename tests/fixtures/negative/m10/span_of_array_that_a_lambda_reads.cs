using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Func<int> first = () => a[0];
        Span<int> span = a;
        span[0] = 5;
        return first();
    }
}
