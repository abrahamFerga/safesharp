using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        Stack<int> stack = new();
        HashSet<int> numbers = [1, 2];
        Console.WriteLine(numbers.Count + stack.Count);
    }
}
