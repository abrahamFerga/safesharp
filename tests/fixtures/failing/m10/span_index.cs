using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        Span<int> span = data.AsSpan(1);
        for (int i = 0; i < 3; i++)
        {
            Console.WriteLine(span[i]);
        }
    }
}
