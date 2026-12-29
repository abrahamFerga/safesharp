using System;

static class Program
{
    static int Main()
    {
        Span<int> span = default;
        for (int i = 0; i < 2; i++)
            span = new int[] { i };
        return span[0];
    }
}
