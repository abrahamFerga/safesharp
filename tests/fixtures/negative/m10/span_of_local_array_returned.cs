using System;

static class Program
{
    static ReadOnlySpan<int> Local() { int[] a = { 1, 2, 3 }; return a; }

    static int Main()
    {
        return Local()[0];
    }
}
