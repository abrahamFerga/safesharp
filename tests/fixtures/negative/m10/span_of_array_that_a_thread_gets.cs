using System;
using SafeSharp;

sealed class Clear : IJob
{
    private readonly int[] _numbers;

    public Clear(int[] numbers) { _numbers = numbers; }

    public void Run() => _numbers.AsSpan().Clear();
}

static class Program
{
    static int Main()
    {
        int[] numbers = { 1, 2 };
        ReadOnlySpan<int> span = numbers;
        using var worker = Threads.Start(new Clear(numbers));
        return span[0];
    }
}
