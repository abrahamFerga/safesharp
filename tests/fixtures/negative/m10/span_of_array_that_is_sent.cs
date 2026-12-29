using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var channel = new Channel<int[]>(1);
        int[] numbers = { 1, 2 };
        Span<int> span = numbers;
        channel.Send(numbers);
        span[0] = 3;
        return 0;
    }
}
