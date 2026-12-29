using System;
using System.Collections.Generic;

enum Color { Red, Green }

struct Range
{
    public (int First, int Last) Ends;
    public (string? Name, double Weight) Label;

    public (int, int) Swapped() => (Ends.Last, Ends.First);
}

sealed class Shelf
{
    private readonly List<(string Name, int Count)> _items = new();
    private (string, int) _last = ("nothing", 0);

    public (string Name, int Count) Last { get; private set; } = ("none", -1);

    public void Add(string name, int count)
    {
        _items.Add((name, count));
        _last = (name, count);
        Last = _last;
    }

    public (int Total, string Longest) Summary()
    {
        int total = 0;
        string longest = "";
        foreach (var (name, count) in _items)
        {
            total += count;
            if (name.Length > longest.Length)
            {
                longest = name;
            }
        }

        return (total, longest);
    }

    public string Before() => _last.Item1;
}

static class Program
{
    static (int, string) Pair(int n) => (n, "p" + n);

    static (int Sum, int Product) Both(int a, int b)
    {
        return (Sum: a + b, Product: a * b);
    }

    static int Trace(string text, int value)
    {
        Console.WriteLine($"{text} {value}");
        return value;
    }

    static int Total((int, int) pair) => pair.Item1 + pair.Item2;

    static void Grow(ref (int Count, string Text) state)
    {
        state.Count++;
        state.Text += "!";
        state.Count *= 3;
    }

    static void Half(in (long, long) pair) => Console.WriteLine((pair.Item1 + pair.Item2) / 2);

    static (T, int) Tag<T>(T value, int tag) where T : unmanaged => (value, tag);

    static int Main()
    {
        (int, string) t = (1, "a");
        Console.WriteLine($"{t.Item1} {t.Item2}");
        t.Item1 = 5;
        t.Item2 = t.Item2 + "b";
        (int Number, string Text) named = t;
        named.Number += 2;
        Console.WriteLine($"{named.Number} {named.Text} {named.Item1} {t.Item1}");

        var both = Both(3, 4);
        Console.WriteLine($"{both.Sum} {both.Product}");

        (long Wide, string? Maybe) wide = t;
        Console.WriteLine($"{wide.Wide} {wide.Maybe}");
        wide.Maybe = null;
        Console.WriteLine(wide.Maybe == null);
        (long, double) literal = (1, 2);
        Console.WriteLine(literal.Item2 == 2);

        (int A, (string B, Color C) D) nested = (1, ("x", Color.Green));
        nested.D.B += "y";
        nested.D.C = Color.Red;
        var inner = nested.D;
        inner.B = "changed";
        Console.WriteLine($"{nested.A} {nested.D.B} {(int)nested.D.C} {inner.B}");

        (string, int) late;
        late.Item2 = 4;
        late.Item1 = "late";
        Console.WriteLine($"{late.Item1} {late.Item2}");

        Grow(ref named);
        Console.WriteLine($"{named.Number} {named.Text}");
        (long, long) h = (3, 5);
        Half(in h);
        Console.WriteLine(Total((1, 2)) + Total(0));

        var shelf = new Shelf();
        shelf.Add("screw", 100);
        shelf.Add("screwdriver", 2);
        var (total, longest) = shelf.Summary();
        Console.WriteLine($"{total} {longest} {shelf.Before()} {shelf.Last.Name} {shelf.Last.Count}");

        var range = new Range();
        Console.WriteLine($"{range.Ends.First} {range.Label.Name == null}");
        range.Ends = (3, 9);
        range.Ends.First = 4;
        range.Label = ("r", 0.5);
        var (last, first) = range.Swapped();
        Console.WriteLine($"{first} {last} {range.Label.Name} {range.Label.Weight == 0.5}");

        var tagged = Tag(2.5, 7);
        Console.WriteLine($"{tagged.Item1 == 2.5} {tagged.Item2}");
        var tags = Tag((1, "c"[0]), 8);
        Console.WriteLine($"{tags.Item1.Item1} {tags.Item2}");

        var seven = (1, 2, 3, 4, "five", 6, 7L);
        Console.WriteLine(seven.Item5 + seven.Item7);
        _ = (Trace("first", 1), Trace("second", 2));
        var copy = Pair(9) with { Item1 = 10 };
        Console.WriteLine($"{copy.Item1} {copy.Item2}");
        return default((int, int)).Item1;
    }

    static int Total(int t) => t;
}
