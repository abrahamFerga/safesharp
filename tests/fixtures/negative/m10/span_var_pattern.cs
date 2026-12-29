using System;

static class Program
{
    static void Main()
    {
        int[] a = [1, 2];
        Span<int> s = a;
        if (s is var t)
        {
            a[0] = 5;
            t[0] = 1;
        }

        Console.WriteLine();
    }
}
