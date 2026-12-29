using System;

static class Program
{
    static int Main()
    {
        int n = 3;
        ReadOnlySpan<int> span = [];
        if (n > 2)
        {
            span = n > 3 ? new int[] { n } : default;
        }
        
        return span.Length;
    }
}
