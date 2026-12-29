using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        ReadOnlySpan<int> span = data;
        int length = int.MaxValue;
        Console.WriteLine(span.Slice(2, length).Length);
    }
}
