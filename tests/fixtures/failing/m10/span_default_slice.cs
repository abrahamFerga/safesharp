using System;

static class Program
{
    static void Main()
    {
        ReadOnlySpan<int> span = default;
        Console.WriteLine(span.Slice(0).Length);
        Console.WriteLine(span.Slice(1).Length);
    }
}
