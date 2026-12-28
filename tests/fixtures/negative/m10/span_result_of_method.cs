using System;

static class Program
{
    static Span<int> Rest(Span<int> s) => s.Slice(1);

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> rest = Rest(a);
        a[0] = 5;
        rest[0] = 6;
        return a[1];
    }
}
