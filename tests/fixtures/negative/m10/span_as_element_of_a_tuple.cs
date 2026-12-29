using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        var pair = (span, 1);
        return pair.Item2;
    }
}
