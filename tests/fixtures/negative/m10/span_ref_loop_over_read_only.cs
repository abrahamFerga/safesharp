using System;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<int> span = [1, 2];
        foreach (ref int x in span)
        {
            x++;
        }
        return span[0];
    }
}
