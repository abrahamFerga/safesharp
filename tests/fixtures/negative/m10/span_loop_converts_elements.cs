using System;

static class Program
{
    static int Main()
    {
        Span<int> span = [1, 2];
        long sum = 0;
        foreach (long x in span)
        {
            sum += x;
        }
        return (int)sum;
    }
}
