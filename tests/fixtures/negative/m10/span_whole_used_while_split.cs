using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> all = a;
        Spans.Split(all, 1, out var first, out var second);
        all[0] = 5;
        second[0] = first[0];
        return a[1];
    }
}
