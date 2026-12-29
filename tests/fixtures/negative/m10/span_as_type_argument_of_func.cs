using System;

static class Program
{
    static int Apply(Func<ReadOnlySpan<int>, int> f, int[] a) => f(a);

    static int Main()
    {
        return Apply(s => s.Length, new int[2]);
    }
}
