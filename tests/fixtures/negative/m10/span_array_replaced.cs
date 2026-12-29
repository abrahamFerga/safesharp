using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a.AsSpan(1);
        a = new int[1];
        return span[0] + a.Length;
    }
}
