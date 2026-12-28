using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1 };
        int[] b = { 2 };
        Span<int> span = Console.Read() > 0 ? a : b;
        b[0] = 3;
        return span[0];
    }
}
