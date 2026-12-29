using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2 };
        a.AsSpan().Reverse();
        return a[0];
    }
}
