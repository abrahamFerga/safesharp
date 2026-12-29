using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var queue = new PriorityQueue<(int, string), int>();
        queue.Enqueue((1, "x"), 5);
        Console.WriteLine(queue.TryDequeue(out var first, out int priority) ? first.Item2.Length : 0);
    }
}
