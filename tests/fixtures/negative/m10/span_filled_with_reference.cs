using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        ref int first = ref span[0];
        span.Fill(3);
        return first;
    }
}
