using System;
using System.Collections.Generic;

struct Pairs { public (int Number, double Weight) First; public (string? Text, long Size) Second; }

sealed class Table { public (int, int) Corner; public (int Count, double Weight)[] Rows = new (int, double)[2]; }

static class Program
{
    static void Main()
    {
        (int Number, double Weight, string Name) t = (1, 2, "x");
        Console.WriteLine($"{int.TryParse("42", out t.Number)} {double.TryParse("2.5", out t.Weight)} {t.Number} {t.Weight} {t.Name}");
        Console.WriteLine($"{int.TryParse("z", out t.Number)} {t.Number}");

        Pairs pairs = default;
        long.TryParse("-7", out pairs.Second.Size);
        double.TryParse("1e3", out pairs.First.Weight);
        Console.WriteLine($"{pairs.Second.Size} {pairs.First.Weight} {pairs.First.Number}");

        var table = new Table();
        int.TryParse("5", out table.Corner.Item2);
        int.TryParse("6", out table.Rows[1].Count);
        Console.WriteLine($"{table.Corner.Item2} {table.Rows[1].Count}");

        int? n = int.TryParse("12", out var found) ? found : null;
        (int three, bool ok) = (int.Parse("3"), bool.TryParse("true", out bool b) && b);
        Console.WriteLine($"{n!.Value} {three} {ok}");

        var map = new Dictionary<string, (string?, int)>();
        foreach (var part in "a=1,b=22".Split(','))
        {
            var sides = part.Split('=');
            map[sides[0]] = (sides[1], int.Parse(sides[1]));
        }

        foreach (var (key, (text, number)) in map) { Console.WriteLine($"{key,3} {text} {number:X2}"); }

        var names = new (string, int)[] { ("b", 1), ("a", 2) };
        Array.Reverse(names);
        Console.WriteLine($"{names[0].Item1} {Array.IndexOf(names, ("b", 1))}");
        var optional = new int?[] { 1, null };
        Array.Reverse(optional);
        Console.WriteLine($"{optional[0] == null} {Array.IndexOf(optional, 1)}");
    }
}
