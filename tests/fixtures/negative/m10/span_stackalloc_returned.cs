using System;

static class Program
{
    static Span<int> Make()
    {
        Span<int> span = stackalloc int[3];
        return span;
    }

    static int Main()
    {
        return Make().Length;
    }
}
