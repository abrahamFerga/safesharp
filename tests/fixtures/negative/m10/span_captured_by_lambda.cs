using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> span = a;
        Func<int> first = () => span[0];
        return first();
    }
}
