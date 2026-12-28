using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        a.AsSpan(0, 2).CopyTo(a.AsSpan(1));
        return a[1];
    }
}
