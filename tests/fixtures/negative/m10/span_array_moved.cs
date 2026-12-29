using System;

static class Program
{
    static int Take(int[] a) => a.Length;

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a;
        int length = Take(a);
        return span[0] + length;
    }
}
