using System;
using System.Collections.Generic;
using Number = int;
using Names = System.Collections.Generic.List<string>;
using Text = System.Text.StringBuilder;
using static System.Math;

// params, primary constructors, raw strings, aliases and goto.
sealed class Node(int value)
{
    public int Value = value;
}

sealed class Counter(string name, int start)
{
    private int _count = start;
    private readonly string _label = name + ":";

    public string Label { get; } = name.Substring(1);

    public string Next() => _label + ++_count;
}

readonly struct Size(int width, int height)
{
    public readonly int Width = width;
    public readonly int Area = width * height;
}

sealed class Pair<T>(T first, T second)
{
    public T First = first;
    public T Second { get; set; } = second;
}

sealed class Kept(int number, string name, Node node, List<int> list)
{
    public int Number() => number;

    public string Name() => name + number;

    public void Add(int value)
    {
        number += value;
        node.Value += value;
        list.Add(value);
        name = name + "+";
    }

    public int Total() => node.Value + list.Count;

    public Node Inner() => node;

    public Node Replace(Node next)
    {
        int before = node.Value;
        node = next;
        return new Node(before);
    }
}

sealed class Wrapper<T>(T item)
{
    private int _reads = 0;

    public T Item()
    {
        _reads++;
        return item;
    }
}

static class Program
{
    static int Sum(params int[] numbers)
    {
        int sum = 0;
        foreach (int number in numbers)
        {
            sum += number;
        }

        return sum + numbers.Length * 1000;
    }

    static string Join(string separator, params string[] parts)
    {
        string text = "";
        for (int i = 0; i < parts.Length; i++)
        {
            text += i == 0 ? parts[i] : separator + parts[i];
        }

        return text;
    }

    static int First(params Node?[] nodes) => nodes.Length == 0 ? -1 : nodes[0]!.Value;

    static int Find(int wanted)
    {
        int steps = 0;
        for (int i = 0; i < 10; i++)
        {
            var row = new Node(i);
            for (int j = 0; j < 10; j++)
            {
                var cell = new Node(row.Value * j);
                steps++;
                if (cell.Value == wanted)
                {
                    goto found;
                }

                if (steps > 60)
                {
                    goto stopped;
                }
            }
        }

    stopped:
        return -steps;

    found:
        Console.Write("found ");
        return steps;
    }

    static void Skip(bool skip)
    {
        if (skip)
        {
            goto end;
        }

        Console.Write("not skipped ");
    end:
        Console.WriteLine("end");
    }

    static void Main()
    {
        Console.WriteLine(Sum());
        Console.WriteLine(Sum(1));
        Console.WriteLine(Sum(1, 2, 3));
        Console.WriteLine(Sum(new int[] { 4, 5 }));
        Console.WriteLine(Join(", ", "a", "b" + "c", "d"));
        Console.WriteLine(Join("-"));
        Console.WriteLine(First(new Node(3), null));
        Console.WriteLine(First());

        var counter = new Counter("tick", 5);
        Console.WriteLine(counter.Next() + counter.Next() + counter.Label);
        var size = new Size(3, 4);
        Console.WriteLine(size.Width + size.Area + default(Size).Area);
        var pair = new Pair<Node>(new Node(1), new Node(2));
        Console.WriteLine(pair.First.Value + pair.Second.Value);
        Console.WriteLine(new Pair<string>("x", "y").Second);

        var kept = new Kept(1, "k", new Node(10), new List<int>());
        kept.Add(5);
        kept.Add(6);
        Console.WriteLine(kept.Number() + kept.Name() + kept.Total());
        kept.Inner().Value = 40;
        Console.WriteLine(kept.Total());
        Console.WriteLine(kept.Replace(new Node(100)).Value + kept.Total());
        var wrapper = new Wrapper<string>("wrapped");
        Console.WriteLine(wrapper.Item());

        Number number = 5;
        var names = new Names();
        names.Add("alias");
        var builder = new Text();
        builder.Append(names[0]).Append(number);
        Console.WriteLine(builder.ToString());
        Console.WriteLine(Max(number, 9));

        Console.WriteLine("""a "raw" \n string""");
        Console.WriteLine("""
            first
              "second" {0}
            third
            """);
        Console.WriteLine($"""{number} "of" {names[0]}""");
        Console.WriteLine($$"""
            { "value": {{number}} }
            """);

        Console.WriteLine(Find(12));
        Console.WriteLine(Find(1000));
        Skip(true);
        Skip(false);
    }
}
