using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var stack = new Stack<int>();
        stack.Push(1);
        Console.Write(stack.Pop());
        stack.Pop();
    }
}
