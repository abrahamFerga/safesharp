using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        a.AsSpan().Sort((x, y) => a[0] * (x - y));
        return a[0];
    }
}
