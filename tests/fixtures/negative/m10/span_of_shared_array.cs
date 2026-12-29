using System;

static class Program
{
    static int Change(in int[] a) { Span<int> span = a; span[0] = 1; return a[0]; }

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        return Change(in a);
    }
}
