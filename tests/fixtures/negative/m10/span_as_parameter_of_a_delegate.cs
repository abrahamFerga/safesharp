using System;

delegate int First(ReadOnlySpan<int> span);

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        return a.Length;
    }
}
