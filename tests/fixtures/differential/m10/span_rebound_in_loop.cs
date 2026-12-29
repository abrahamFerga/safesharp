using System;

static class Program
{
    static int Run(int rounds)
    {
        int[] a = { 1, 2, 3 };
        int[] b = { 4, 5, 6 };
        int n = 0;
        Span<int> x = a;
        Span<int> y = b;
        x = y;
        while (n < rounds)
        {
            n++;
            y = x.Slice(1);
        }

        // Without a round, x has a loan of y, and nothing uses x any more. With one, y has a loan of x, and not of itself.
        y[0] = 7;
        return y[0] * 10 + b[2] + b[1] * 100;
    }

    static int Main()
    {
        Console.WriteLine($"{Run(0)} {Run(1)} {Run(2)}");
        return 0;
    }
}
