using System;
using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var turns = new Queue<Queue<int>>();
        for (int i = 1; i < 4; i++)
        {
            var queue = new Queue<int>();
            for (int k = 0; k < i; k++)
            {
                queue.Enqueue(i * 10 + k);
            }

            turns.Enqueue(queue);
        }

        turns.Peek().Enqueue(99);
        int steps = 0;
        while (turns.TryDequeue(out var queue))
        {
            if (queue.TryDequeue(out int value))
            {
                Console.WriteLine(value);
                turns.Enqueue(queue);
            }

            steps++;
        }

        var stack = new Stack<Stack<int[]>>();
        stack.Push(new Stack<int[]>());
        stack.Peek().Push(new int[] { 1, 2 });
        stack.Peek().Push(new int[] { 3 });
        stack.Push(new Stack<int[]>());
        while (stack.TryPop(out var top))
        {
            while (top.TryPop(out var array))
            {
                steps += array[0] * 100;
            }
        }

        return steps % 100;
    }
}
