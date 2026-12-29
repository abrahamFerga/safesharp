using System;

static class Program
{
    static int Both(Span<int> first, Span<int> second) => first[0] + second[0];

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        return Both(span, span);
    }
}
