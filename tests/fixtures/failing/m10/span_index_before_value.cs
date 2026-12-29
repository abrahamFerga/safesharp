using System;

static class Program
{
    static int Log(int value) { Console.WriteLine(value); return value; }

    static void Main()
    {
        int[] data = { 1, 2, 3 };
        Span<int> span = data;
        span[Log(3)] = Log(1);
    }
}
