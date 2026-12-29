using System;

static class Program
{
    static void Skip(ref Span<int> span) => span = span.Slice(1);

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        Skip(ref span);
        return span[0];
    }
}
