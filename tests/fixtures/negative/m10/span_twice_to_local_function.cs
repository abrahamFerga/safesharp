using System;

static class Program
{
    static void Main()
    {
        int[] a = [1, 2];
        static void Two(Span<int> x, ReadOnlySpan<int> y)
        {
            x[0] = y[1];
        }

        Two(a, a);
        Console.WriteLine();
    }
}
