using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int[] numbers = [1, 2, 3];
        int[] part = numbers[1..];
        Console.WriteLine(part.Length);
    }
}
