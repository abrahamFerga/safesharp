using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> all = a;
        Spans.Split(all, 1, out var first, out _);
        Spans.Split(all, 2, out var other, out _);
        first[0] = other[1];
        return a[0];
    }
}
