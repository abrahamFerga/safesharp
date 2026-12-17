using System;

struct Range { public int From, To; }

sealed class Cache { public int Hits; public Range Last; }

static class Program
{
    static bool TryDivide(int a, int b, out int quotient, out int remainder)
    {
        if (b == 0) { quotient = remainder = 0; return false; }
        quotient = a / b;
        remainder = a % b;
        return true;
    }

    static void Create(int size, out Range range) { range = new Range { From = 1 }; range.To = size; }
    static void Both(out int a, out int b) { a = 1; b = 2; a = b + a; }
    static void Forward(out Range range) => Create(8, out range);

    static int Main()
    {
        if (TryDivide(17, 5, out int q, out var r)) Console.WriteLine($"{q} {r}");
        Console.WriteLine(TryDivide(1, 0, out q, out _));
        Console.WriteLine(q);
        int[] items = new int[3];
        TryDivide(100, 7, out items[2], out _);
        Console.WriteLine($"{items[0]} {items[1]} {items[2]}");
        var cache = new Cache();
        Create(40, out cache.Last);
        Both(out cache.Hits, out cache.Last.From);
        Console.WriteLine($"{cache.Hits} {cache.Last.From} {cache.Last.To}");
        Forward(out var range);
        Console.WriteLine(range.To);
        return r;
    }
}
