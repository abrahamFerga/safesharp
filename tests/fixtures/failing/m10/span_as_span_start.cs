using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        int start = -data.Length;
        Console.WriteLine(data.AsSpan(start).Length);
    }
}
