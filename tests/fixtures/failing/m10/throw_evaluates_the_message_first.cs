using System;

static class Program
{
    static int Main()
    {
        int[] numbers = { 1 };
        throw new Exception($"never {numbers[Console.Read() + 2]}");
    }
}
