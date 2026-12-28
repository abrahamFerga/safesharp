using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> rest = a;
        Spans.Split(rest, 1, out var first, out rest);
        a[1] = 5;
        return first[0] + rest[0];
    }
}
