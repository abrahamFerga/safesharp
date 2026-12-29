using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        int[] b = { 4 };
        ReadOnlySpan<int> span = a;
        int sum = 0;
        for (int i = 0; i < 2; i++)
        {
            b[0] = i;
            sum += span[0];
            span = b;
        }
        return sum;
    }
}
