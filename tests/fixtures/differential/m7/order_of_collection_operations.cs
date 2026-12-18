using System;
using System.Collections.Generic;

sealed class Holder
{
    public List<int> Items = new List<int> { 10, 20, 30 };
}

static class Program
{
    static int Say(string what, int value)
    {
        Console.Write(what);
        return value;
    }

    static List<int> Create(string what)
    {
        Console.Write(what);
        return new List<int> { 1, 2, 3 };
    }

    static void Main()
    {
        var list = new List<int> { Say("a", 1), Say("b", 2), Say("c", 3) };
        list[Say("d", 0)] = Say("e", 5);
        list[Say("f", 1)] += Say("g", 6);
        Console.Write(list[Say("h", 2)]++);
        list.Insert(Say("i", 1), Say("j", 7));
        list.Insert(item: Say("k", 8), index: Say("l", 0));
        Create("m")[Say("n", 0)] = Say("o", 1);
        Console.WriteLine($"{Create("p")[Say("q", 2)]}{Create("r").Count}");
        foreach (int item in list)
        {
            Console.Write($"{item} ");
        }

        foreach (int item in Create("s"))
        {
            if (item == 2)
            {
                continue;
            }

            Console.Write(item);
        }

        // The reference moves on to the list in another object, but the loop stays with its own.
        var holder = new Holder();
        foreach (int item in holder.Items)
        {
            if (item == 30)
            {
                break;
            }

            Console.Write($" {item}");
        }

        Console.WriteLine();
        var queue = new Queue<int>();
        queue.Enqueue(1);
        queue.Enqueue(queue.Dequeue() + queue.Count);
        var stack = new Stack<int>();
        stack.Push(3);
        stack.Push(stack.Peek() + stack.Count * 10 + stack.Pop());
        Console.WriteLine($"{queue.Peek()} {stack.Pop()} {stack.TryPop(out int none)} {none} {queue.TryDequeue(out _)} {queue.Count}");
    }
}
