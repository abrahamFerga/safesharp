using System;
using System.Collections.Generic;

/// <summary>Objects and structs of the program as keys; each call of Equals and GetHashCode is visible.</summary>
sealed class Name : IEquatable<Name>, IComparable<Name>
{
    private readonly string _first;

    public Name(string first)
    {
        _first = first;
    }

    public string First => _first;

    public bool Equals(Name? other)
    {
        Console.Write($"{_first}={(other == null ? "null" : other._first)} ");
        return other != null && _first == other._first;
    }

    public override bool Equals(object? other) => other is Name name && Equals(name);

    public override int GetHashCode()
    {
        Console.Write($"#{_first} ");
        return _first.Length;
    }

    public int CompareTo(Name? other) => other == null ? 1 : _first.CompareTo(other._first);
}

struct Cell : IEquatable<Cell>
{
    public int X;
    public int Y;

    public Cell(int x, int y)
    {
        X = x;
        Y = y;
    }

    public readonly bool Equals(Cell other) => X == other.X && Y == other.Y;

    public override readonly bool Equals(object? other) => other is Cell cell && Equals(cell);

    public override readonly int GetHashCode() => HashCode.Combine(X, Y);
}

struct Outer
{
    public int Before;
    public Plain Inner;
}

struct Plain
{
    public string? Text;
    public bool Flag;
}

sealed class Item
{
    public int Value;
}

static class Program
{
    static void Main()
    {
        var ages = new Dictionary<Name, int>();
        Console.WriteLine(ages.ContainsKey(new Name("nobody")));
        ages.Add(new Name("ann"), 1);
        ages[new Name("bob")] = 2;
        ages[new Name("ann")] = 3;
        var eve = new Name("eve");
        Console.WriteLine(ages.TryAdd(new Name("bob"), 9));
        Console.WriteLine(ages.TryGetValue(eve, out int missing));
        Console.WriteLine(missing);
        Console.WriteLine(ages.Remove(new Name("bob")));
        ages[eve] = 4;
        for (int i = 0; i < 12; i++)
        {
            ages[new Name($"n{i}")] = i;
        }

        foreach (var (name, age) in ages)
        {
            Console.Write($"{name.First}:{age} ");
        }

        foreach (var name in ages.Keys)
        {
            Console.Write($"{name.First} ");
        }

        Console.WriteLine(ages[new Name("n7")]);
        Console.WriteLine(ages.Remove(new Name("n7"), out int removed));
        Console.WriteLine(removed);

        var names = new HashSet<Name> { new Name("b"), new Name("a"), new Name("b") };
        Console.WriteLine(names.Count);
        Console.WriteLine(names.Remove(new Name("a")));
        names.Clear();
        Console.WriteLine(names.Contains(new Name("b")));

        var cells = new Dictionary<Cell, Item>();
        for (int x = 0; x < 20; x++)
        {
            for (int y = 0; y < 20; y++)
            {
                cells[new Cell(x, y)] = new Item { Value = (x * y) };
            }
        }

        cells[new Cell(3, 4)].Value++;
        Console.WriteLine($"{cells.Count} {cells[new Cell(3, 4)].Value} {cells.ContainsKey(new Cell(20, 0))}");

        var outers = new HashSet<Outer> { new Outer { Before = 1, Inner = new Plain { Text = "x" } } };
        Console.WriteLine(outers.Contains(new Outer { Before = 1, Inner = new Plain { Text = "x" } }));
        Console.WriteLine(outers.Contains(new Outer { Before = 1, Inner = new Plain { Text = "x", Flag = true } }));

        var waiting = new Queue<Name>();
        waiting.Enqueue(new Name("q1"));
        waiting.Enqueue(new Name("q2"));
        Console.WriteLine(waiting.Contains(new Name("q2")));
        var pile = new Stack<Name>();
        pile.Push(new Name("s1"));
        pile.Push(new Name("s2"));
        Console.WriteLine(pile.Contains(new Name("s1")));
        var sorted = new SortedDictionary<Name, List<int>>();
        sorted[new Name("z")] = new List<int> { 1 };
        sorted[new Name("y")] = new List<int> { 2 };
        sorted[new Name("z")].Add(3);
        // The value comes from the collection and never from the key, so the key can be given away while the value is used.
        var key = new Name("y");
        var found = sorted[key];
        ages[key] = 5;
        found.Add(4);
        foreach (var (name, values) in sorted)
        {
            Console.WriteLine($"{name.First} {values.Count}");
        }
    }
}
