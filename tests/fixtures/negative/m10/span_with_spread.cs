using System;

static class Program
{
    static int Main()
    {
        Span<int> span = [.. new int[] { 1 }];
        return span[0];
    }
}
