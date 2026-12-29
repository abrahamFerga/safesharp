using System;

static class Program
{
    static int Main()
    {
        (int, int)[] a = { (1, 2), (3, 4) };
        Span<(int, int)> span = a;
        int sum = 0;
        foreach (var (x, y) in span)
        {
            span[1] = (0, 0);
            sum += x * y;
        }
        return sum;
    }
}
