using System;
using System.Collections.Generic;

struct Counter
{
    public int Value;

    public int Next()
    {
        Value++;
        return Value;
    }
}

static class Limits
{
    public static readonly Counter Start = new Counter { Value = 5 };
    public static readonly string Name = "n" + "ame";
    public static readonly int Wrapped = unchecked(int.MaxValue + One);
    public static readonly double Third = 1.0 / 3;
    private const int One = 1;
}

sealed class Tally(int count, string name)
{
    public int Up() => ++count;

    public string Text() => $"{name}:{count}";

    public void Rename(string other) => name = other;
}

sealed class Node
{
    public int Value;
    public Node? Next;
}

sealed class Holder(Node? node)
{
    public int Sum() => node is { Value: var a, Next: { Value: var b } } ? a + b : -1;

    public void Replace(Node? other) => node = other;

    public Node? Take()
    {
        var old = node;
        node = null;
        return old;
    }
}

static class Program
{
    static int First()
    {
        int Local(int x) => x <= 0 ? 0 : x + Local(x - 1);
        return Local(4);
    }

    static int Second()
    {
        int Local(int x) => x * 2;
        T Same<T>(T x) => x;
        return Same(Local(4));
    }

    static string Kind(string? text) => text switch
    {
        null => "null",
        [] => "empty",
        ['a', ..] when text.Length > 3 => "long a",
        ['a', .., 'z'] => "a to z",
        { Length: 1 } => "one",
        "word" => "word",
        _ => "other",
    };

    static int Sum(int[]? values) => values switch
    {
        null => -1,
        [] => 0,
        [var only] => only,
        [var first, .., var last] => first * 100 + last,
    };

    static Node? Make(int value, bool exists)
    {
        Console.WriteLine($"make {value}");
        return exists ? new Node { Value = value } : null;
    }

    static int Early(bool stop)
    {
        Node?[] nodes = [new Node { Value = 1 }, new Node { Value = stop ? 2 : 3 }];
        foreach (var node in nodes)
        {
            for (int i = 0; ; i++)
            {
                List<int> list = [i, node!.Value];
                if (list[^1] == 2 && i == 3)
                {
                    goto done;
                }

                if (i > 5)
                {
                    break;
                }
            }
        }

        return -1;
    done:
        return nodes[^1]!.Value;
    }

    static void Main()
    {
        Console.WriteLine($"{Limits.Start.Next()} {Limits.Start.Next()} {Limits.Start.Value}");
        var start = Limits.Start;
        Console.WriteLine($"{start.Next()} {start.Next()} {Limits.Start.Value}");
        var tally = new Tally(3, "t");
        tally.Up();
        tally.Rename("u");
        tally.Up();
        Console.WriteLine(tally.Text());
        var holder = new Holder(new Node { Value = 1, Next = new Node { Value = 2 } });
        Console.WriteLine(holder.Sum());
        var taken = holder.Take();
        Console.WriteLine($"{holder.Sum()} {taken?.Value ?? -5}");
        holder.Replace(taken);
        Console.WriteLine(holder.Sum());
        Console.WriteLine($"{First()} {Second()}");
        string?[] texts = [null, "", "abcd", "az", "q", "word", "xy", "a"];
        foreach (var text in texts)
        {
            Console.WriteLine(Kind(text));
        }

        Console.WriteLine($"{Sum(null)} {Sum([])} {Sum([7])} {Sum([1, 2])} {Sum([1, 2, 3])}");
        Console.WriteLine($"{Early(true)} {Early(false)}");
        Console.WriteLine(Make(1, true)?.Value ?? 0);
        Console.WriteLine(Make(2, false)?.Value ?? 0);
        Node? kept = null;
        kept ??= Make(3, true);
        kept ??= Make(4, true);
        Console.WriteLine(kept?.Value ?? 0);
        switch (Make(5, true))
        {
            case { Value: > 5 }:
                Console.WriteLine("big");
                break;
            case { Next: null } when First() == 10:
                Console.WriteLine("last");
                break;
            default:
                Console.WriteLine("none");
                break;
        }
    }
}
