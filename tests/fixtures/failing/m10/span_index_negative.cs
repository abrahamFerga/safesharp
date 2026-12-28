using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        ReadOnlySpan<int> span = data.AsSpan(1);
        int at = data.Length - 4;
        Console.WriteLine(span[at]);
    }
}
