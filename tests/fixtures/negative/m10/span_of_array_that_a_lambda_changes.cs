using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Action change = () => a[0] = 4;
        ReadOnlySpan<int> span = a;
        change();
        return span[0];
    }
}
