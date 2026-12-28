using System;
using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var numbers = new List<string> { "one", "two" };
        Console.WriteLine(numbers.Count);
        throw new InvalidOperationException($"bad: {numbers[1]} 😀 {numbers.Count}");
    }
}
