using System;
using System.Collections.Generic;

static class Program
{
    static int Count(params List<int> numbers) => numbers.Count;

    static void Main()
    {
        Console.WriteLine(Count(1, 2));
    }
}
