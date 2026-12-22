using System;
using System.Collections.Generic;

static class Program
{
    static int Say(string what, int value)
    {
        Console.Write(what);
        return value;
    }

    static Dictionary<int, int> Create(string what)
    {
        Console.Write(what);
        return new Dictionary<int, int> { [1] = 10, [2] = 20 };
    }

    static void Main()
    {
        var map = new Dictionary<int, int> { { Say("a", 1), Say("b", 10) }, { Say("c", 2), Say("d", 20) } };
        var other = new Dictionary<int, int>(Say("e", 4)) { [Say("f", 1)] = Say("g", 1), [Say("h", 1)] = Say("i", 2) };
        map[Say("j", 3)] = Say("k", 30);
        map[Say("l", 1)] += Say("m", 5);
        Console.Write(map[Say("n", 2)]++);
        map.Add(value: Say("o", 40), key: Say("p", 4));
        map[map.Count] = map.Count + map[1];
        Create("q")[Say("r", 1)] = Say("s", 1);
        Console.WriteLine($"{Create("t")[Say("u", 2)]}{other[1]}{other.Count}");
        foreach (var (key, value) in map)
        {
            Console.Write($"{key}={value} ");
        }

        foreach (int key in Create("v").Keys)
        {
            Console.Write(key);
        }

        foreach (int value in Create("w").Values)
        {
            Console.Write(value);
        }

        // A removed value can be put back under another key.
        if (map.Remove(1, out int removed))
        {
            map[removed] = map.Remove(2) ? map.Count : 0;
        }

        Console.WriteLine();
        foreach (var pair in map)
        {
            Console.Write($"{pair.Key}={pair.Value} ");
        }

        Console.WriteLine(map.Count);
    }
}
