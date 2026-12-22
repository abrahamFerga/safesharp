using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var queue = new Queue<int>();
        queue.Enqueue(1);
        Console.Write(queue.Dequeue());
        queue.Dequeue();
    }
}
