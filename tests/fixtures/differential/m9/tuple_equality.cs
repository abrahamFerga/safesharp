using System;
using System.Collections.Generic;

static class Program
{
    static int Say(string text, int value) { Console.Write(text); return value; }

    static int Main()
    {
        var a = (1, "x");
        (int N, string S) b = (1, "x");
        Console.WriteLine($"{a == b} {a != b} {a == (2, "x")} {(1, 2) == (1L, 2)}");
        Console.WriteLine((Say("a", 1), Say("b", 2)) == (Say("c", 3), Say("d", 2)));
        (string?, int?) c = (null, null);
        Console.WriteLine($"{c == (null, null)} {c == ("x", 1)} {c != (null, 1)}");
        var nan = (double.NaN, 1);
        Console.WriteLine($"{nan == nan} {nan != nan} {new List<(double, int)> { nan }.Contains(nan)}");
        var deep = ((1, 'c'), (true, 2.5));
        Console.WriteLine($"{deep == ((1, 'c'), (true, 2.5))} {deep == ((1, 'd'), (true, 2.5))}");
        int? n = 4;
        Console.WriteLine($"{(n, 1) == (4, 1)} {(n, 1) == (null, 1)}");
        long wide = 3;
        (int, int) narrow = (3, 4);
        Console.WriteLine(narrow == (wide, 4));
        var list = new List<(string, int)> { ("a", 1), ("b", 2) };
        Console.WriteLine($"{list.Contains(("b", 2))} {list.IndexOf(("b", 3))} {list.Remove(("a", 1))} {list.Count}");
        (string, int)[] array = { ("p", 1), ("q", 2) };
        array[1] = ("r", 3);
        Console.WriteLine($"{array[0].Item1}{array[1].Item1}");
        return 0;
    }
}
