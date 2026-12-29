using System;
using System.Collections.Generic;
using SafeSharp;

// Everything that a method with an IEnumerable<T> accepts, and sequences in lambdas, threads and recursive methods.
internal struct Add : IChange<int>
{
    private readonly int _number;

    public Add(int number)
    {
        _number = number;
    }

    public void Change(ref int value)
    {
        value += _number;
    }
}

internal sealed class Work : IWork<int[]>
{
    public Locked<int> Total { get; } = new(0);

    public void Run(int thread, in int[] shared)
    {
        foreach (int number in Program.Every(shared, 2, thread))
        {
            var add = new Add(number);
            Total.Change(ref add);
        }
    }
}

internal struct Read : IChange<int>
{
    public int Value;

    public void Change(ref int value)
    {
        Value = value;
    }
}

internal sealed class Item
{
    public int Value;
}

internal static class Program
{
    public static IEnumerable<int> Every(IEnumerable<int> numbers, int step, int first)
    {
        int index = 0;
        foreach (int number in numbers)
        {
            if (index % step == first)
            {
                yield return number;
            }

            index++;
        }
    }

    private static int Count<T>(IEnumerable<T> items)
    {
        int count = 0;
        foreach (var item in items)
        {
            count++;
        }

        return count;
    }

    private static string Join(IEnumerable<string> texts)
    {
        string result = "";
        foreach (string text in texts)
        {
            result += text + ";";
        }

        return result;
    }

    private static IEnumerable<(int Index, string Text)> Indexed(IEnumerable<string> texts)
    {
        int index = 0;
        foreach (string text in texts)
        {
            yield return (index, text);
            index++;
        }
    }

    private static IEnumerable<int> Select(IEnumerable<int> numbers, Func<int, int> change)
    {
        foreach (int number in numbers)
        {
            yield return change(number);
        }
    }

    private static IEnumerable<int> Flat(List<List<int>> lists)
    {
        foreach (var list in lists)
        {
            foreach (int number in list)
            {
                yield return number;
            }
        }
    }

    private static IEnumerable<int> Scaled<T>(T[] items, int factor)
        where T : unmanaged
    {
        Func<int, int> scale = n => n * factor;
        int position = 0;
        foreach (var item in items)
        {
            position++;
            yield return scale(position);
        }
    }

    // The same sequence twice, in a method that calls itself.
    private static int Products(IEnumerable<int> numbers, int depth)
    {
        int sum = 0;
        foreach (int a in numbers)
        {
            foreach (int b in numbers)
            {
                sum += a * b;
            }
        }

        return depth == 0 ? sum : sum + Products(new int[] { depth }, 0);
    }

    private static int Depth(int depth)
    {
        int sum = 0;
        foreach (int number in Scaled(new long[] { 5, 6 }, depth))
        {
            sum += number;
            if (depth > 0)
            {
                sum += Depth(depth - 1);
            }
        }

        return sum;
    }

    private static void Main()
    {
        var dictionary = new Dictionary<string, int> { { "a", 1 }, { "b", 2 }, { "c", 3 } };
        dictionary.Remove("b");
        var sorted = new SortedDictionary<string, int> { { "z", 1 }, { "y", 2 } };
        var stack = new Stack<string>();
        stack.Push("under");
        stack.Push("top");
        var queue = new Queue<string>();
        queue.Enqueue("first");
        queue.Enqueue("second");
        queue.Dequeue();
        queue.Enqueue("third");

        Console.WriteLine(Join(new string[] { "x", "y" }));
        Console.WriteLine(Join(new List<string> { "l" }));
        Console.WriteLine(Join(dictionary.Keys));
        Console.WriteLine(Join(sorted.Keys));
        Console.WriteLine(Join(stack));
        Console.WriteLine(Join(queue));
        Console.WriteLine(Join(new HashSet<string> { "h" }));
        Console.WriteLine(Join(new SortedSet<string> { "t", "s" }));
        Console.WriteLine(Count("text") + Count(dictionary.Values) + Count(sorted.Values));
        Console.WriteLine(Count(new List<Item> { new Item(), new Item() }) + Count(new Item?[1]) + Count(new List<string?> { null }));

        foreach (var (index, text) in Indexed(queue))
        {
            Console.WriteLine($"{index} {text}");
        }

        foreach (int number in Flat(new List<List<int>> { new List<int> { 1, 2 }, new List<int>(), new List<int> { 3 } }))
        {
            Console.WriteLine(number);
        }

        // What a lambda captured changes with each round, and a lambda can loop over a sequence that it captured.
        int calls = 0;
        var changed = Select(Select(new int[] { 1, 2, 3 }, n => { calls++; return n * 2; }), n => n + 1);
        foreach (int number in changed)
        {
            Console.WriteLine(number);
        }

        foreach (int number in changed)
        {
            Console.WriteLine(number);
            break;
        }

        Console.WriteLine($"{calls} calls");
        var indexed = Indexed(stack);
        Action show = () =>
        {
            foreach (var pair in indexed)
            {
                Console.WriteLine(pair.Text + pair.Index);
            }
        };
        show();
        show();

        Console.WriteLine(Products(new int[] { 1, 2, 3 }, 4));
        Console.WriteLine(Products(Every(new int[] { 1, 2, 3 }, 2, 0), 0));
        Console.WriteLine(Depth(3));

        var work = new Work();
        var shared = new int[] { 1, 2, 3, 4, 5 };
        Threads.Run(2, in work, in shared);
        var read = new Read();
        work.Total.Change(ref read);
        Console.WriteLine(read.Value);
    }
}
