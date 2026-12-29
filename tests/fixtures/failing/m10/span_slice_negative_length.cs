using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        ReadOnlySpan<int> span = data;
        int length = -data.Length;
        Console.WriteLine(span.Slice(3, length).Length);
    }
}
