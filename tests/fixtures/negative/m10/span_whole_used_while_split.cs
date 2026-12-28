using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> all = a;
        Spans.Split(all, 1, out var first, out var second);
        int x = all[0];
        second[0] = first[0] + x;
        return a[1];
    }
}
