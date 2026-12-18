using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        // The first element moves along the array, and the last ones continue at its start.
        var queue = new Queue<int>(4);
        for (int round = 0; round < 6; round++)
        {
            queue.Enqueue(round * 10 + 1);
            queue.Enqueue(round * 10 + 2);
            queue.Enqueue(round * 10 + 3);
            queue.Dequeue();
            queue.Dequeue();
            Console.Write(queue.Count);
            Console.Write(':');
            for (int value = round * 10 - 10; value <= round * 10 + 3; value++)
            {
                if (queue.Contains(value))
                {
                    Console.Write(' ');
                    Console.Write(value);
                }
            }

            Console.WriteLine();
        }

        var stack = new Stack<int>(2);
        stack.Push(5);
        stack.Push(6);
        stack.Pop();
        Console.WriteLine($"{stack.Contains(5)} {stack.Contains(6)} {stack.Contains(0)}");
    }
}
