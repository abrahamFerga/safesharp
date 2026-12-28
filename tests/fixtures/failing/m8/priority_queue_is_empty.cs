using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var queue = new PriorityQueue<string, int>();
        queue.Enqueue("a", 1);
        Console.WriteLine(queue.Dequeue());
        Console.WriteLine(queue.Dequeue());
    }
}
