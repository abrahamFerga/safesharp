using System;
using System.Collections.Generic;

enum Color { Red, Green }

struct Point { public int X; public int Y; }

static class Program
{
    static bool Give(int value, out int result) { result = value; return value > 0; }
    static bool GiveText(out string result) { result = "text"; return true; }
    static bool GiveColor(out Color result) { result = Color.Green; return true; }
    static bool GivePoint(int x, out Point result) { result = new Point { X = x, Y = x + 1 }; return x % 3 == 0; }
    static bool GiveAny<T>(T value, out T? result) { result = value; return true; }
    static bool GiveValue<T>(T value, out T result) where T : unmanaged { result = value; return true; }

    // The call that declares the variable may not run, and a later one uses the variable.
    static int And(int n) { bool b = n > 5 && Give(n, out int o); Give(n + 1, out o); return b ? -o : o; }
    static int Or(int n) { if (n > 5 || GiveText(out string o)) { GiveText(out o); return o.Length; } return o.Length + 10; }
    static int Conditional(int n) { int r = n > 5 ? (Give(n, out int o) ? o : 1) : 2; Give(7, out o); return o + r; }
    static int OfEnum(int n) { bool b = n > 5 && GiveColor(out Color o); GiveColor(out o); return (int)o + (b ? 1 : 0); }
    static T? OfAny<T>(int n, T value, T other) { bool b = n > 5 && GiveAny(value, out T? o); GiveAny(other, out o); return o; }
    static T OfValue<T>(int n, T value) where T : unmanaged { bool b = n > 5 && GiveValue(value, out T o); GiveValue(value, out o); return o; }

    static int Loop()
    {
        int sum = 0;
        int i = 0;
        while (i > 1 || Give(i + 1, out int o))
        {
            Give(i, out o);
            sum += o;
            i++;
            if (i > 6) { break; }
        }

        return sum;
    }

    static int Fields()
    {
        int sum = 0;
        for (int i = 0; i < 9; i++)
        {
            if (i > 2 && GivePoint(i, out var o)) { sum += o.X; continue; }
            o.X = 3;
            Give(i, out o.Y);
            sum += o.X * o.Y;
        }

        return sum;
    }

    static int OfCollections()
    {
        var queue = new Queue<int>();
        queue.Enqueue(4);
        queue.Enqueue(5);
        var map = new Dictionary<int, int>();
        map[1] = 6;
        if (queue.Count > 5 && queue.TryDequeue(out var first)) { return first; }
        queue.TryDequeue(out first);
        if (map.Count > 5 && map.TryGetValue(1, out var found)) { return found; }
        map.TryGetValue(1, out found);
        return first * 10 + found;
    }

    static int Main()
    {
        Console.WriteLine($"{And(3)} {And(9)} {Or(3)} {Or(9)} {Conditional(3)} {Conditional(9)}");
        Console.WriteLine($"{OfEnum(3)} {OfEnum(9)} {OfAny(3, 4, 5)} {OfAny(9, 4, 5)} {OfValue(3, 6)} {OfValue(9, 7)}");
        Console.WriteLine($"{Loop()} {Fields()} {OfCollections()}");
        return Fields();
    }
}
