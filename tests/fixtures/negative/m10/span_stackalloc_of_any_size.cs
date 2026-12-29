using System;

static class Program
{
    static int Main()
    {
        int n = 3;
        Span<int> span = stackalloc int[n];
        return span[0];
    }
}
