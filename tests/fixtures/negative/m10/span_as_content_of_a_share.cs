using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        int[] numbers = { 1, 2 };
        Span<int> span = numbers;
        var shared = new Shared<Span<int>>(span);
        return 0;
    }
}
