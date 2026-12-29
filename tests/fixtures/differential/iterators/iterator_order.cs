using System;
using System.Collections.Generic;

// When the code of an iterator runs, and when its variables are closed.
internal sealed class Resource : IDisposable
{
    private readonly string _name;

    public Resource(string name)
    {
        _name = name;
        Console.WriteLine($"open {_name}");
    }

    public void Dispose()
    {
        Console.WriteLine($"close {_name}");
    }
}

internal struct Counter
{
    public int Value;

    public IEnumerable<int> Next()
    {
        Value++;
        yield return Value;
        Value++;
        yield return Value;
    }
}

internal static class Program
{
    private static int Show(string name, int value)
    {
        Console.WriteLine($"argument {name}");
        return value;
    }

    private static IEnumerable<int> Steps(int first, int last)
    {
        Console.WriteLine("begin");
        using var outer = new Resource("outer");
        using (var inner = new Resource("inner"))
        {
            yield return first++;
            Console.WriteLine("between");
            yield return first;
        }

        Console.WriteLine("after");
        yield return last;
        Console.WriteLine("end");
    }

    private static int ReturnsFromLoop()
    {
        foreach (int step in Steps(1, 2))
        {
            using var body = new Resource("body");
            return Show("result", step);
        }

        return 0;
    }

    private static IEnumerable<int> Nothing()
    {
        Console.WriteLine("nothing");
        yield break;
    }

    private static IEnumerable<int> Naturals()
    {
        int number = 0;
        while (true)
        {
            Console.WriteLine($"make {number}");
            yield return number;
            number++;
        }
    }

    private static IEnumerable<int> Take(IEnumerable<int> numbers, int count)
    {
        if (count <= 0)
        {
            yield break;
        }

        using var take = new Resource("take");
        foreach (int number in numbers)
        {
            yield return number;
            count--;
            if (count == 0)
            {
                yield break;
            }
        }
    }

    private static IEnumerable<int> Cases(int kind)
    {
        switch (kind)
        {
            case 1:
                yield return 10;
                break;
            case 2:
                yield return 20;
                yield return 21;
                break;
            default:
                yield break;
        }

        yield return 99;
    }

    private static void Main()
    {
        // The arguments are evaluated once, and the code starts with the first round. Each loop starts again.
        var steps = Steps(Show("first", 7), Show("last", 9));
        Console.WriteLine("called");
        foreach (int step in steps)
        {
            Console.WriteLine(step);
            if (step == 8)
            {
                break;
            }
        }

        foreach (int step in steps)
        {
            if (step == 8)
            {
                continue;
            }

            Console.WriteLine(step);
        }

        Console.WriteLine(ReturnsFromLoop());

        // The struct is copied at the call, and once more for each loop.
        var counter = new Counter { Value = 5 };
        var values = counter.Next();
        counter.Value = 100;
        foreach (int value in values)
        {
            Console.WriteLine(value);
        }

        foreach (int value in values)
        {
            Console.WriteLine(value);
        }

        Console.WriteLine(counter.Value);

        foreach (int number in Nothing())
        {
            Console.WriteLine($"never {number}");
        }

        foreach (int number in Take(Naturals(), 3))
        {
            Console.WriteLine($"use {number}");
        }

        foreach (int number in Take(Naturals(), 0))
        {
            Console.WriteLine($"never {number}");
        }

        for (int kind = 0; kind < 3; kind++)
        {
            foreach (int number in Cases(kind))
            {
                Console.WriteLine($"case {kind}: {number}");
            }
        }
    }
}
