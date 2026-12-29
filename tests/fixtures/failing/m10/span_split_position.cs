using System;
using SafeSharp;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        Span<int> span = data;
        Spans.Split(span, 3, out var all, out var none);
        Console.WriteLine(all.Length + none.Length);
        int position = data.Length + 1;
        Spans.Split(data, position, out _, out _);
    }
}
