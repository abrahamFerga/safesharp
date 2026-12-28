using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> all = a;
        Span<int> first = all.Slice(0, 1);
        Span<int> second = all.Slice(1);
        first[0] = second[0];
        return a[0];
    }
}
