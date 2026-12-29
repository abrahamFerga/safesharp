using System;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<int> span = [1, 2, 1];
        return span.LastIndexOf(1);
    }
}
