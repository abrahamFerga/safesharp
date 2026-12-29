using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        ReadOnlySpan<int> span = data.AsSpan(0, 2);
        Console.WriteLine(span.Slice(1, 1)[0]);
        Console.WriteLine(span.Slice(1, 2)[1]);
    }
}
