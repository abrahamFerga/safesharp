using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        ReadOnlySpan<int> span = data;
        Console.WriteLine(span.Slice(3).Length);
        Console.WriteLine(span.Slice(4).Length);
    }
}
