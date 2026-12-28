using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> first = a;
        Span<int> second = a;
        first[0] = 5;
        return second[0];
    }
}
