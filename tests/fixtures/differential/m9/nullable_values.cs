using System;
using System.Collections.Generic;

enum Color { Red, Green, Blue }
struct Point { public int X; public int? Y; }
sealed class Box { public int? Size; public double? Weight { get; set; } public (string, int)? Tag; private int? _n; public int? N { get { Console.Write("get "); return _n; } set { Console.Write("set "); _n = value; } } }

static class Program
{
    static int? Parse(string text) => text.Length == 0 ? null : text.Length;
    static int Loud(int value) { Console.Write("loud "); return value; }
    static int? Null() { Console.Write("null "); return null; }
    static string Show(int? x) => x is { } v ? "" + v : "null";
    static string ShowBool(bool? x) => x == null ? "null" : x.Value ? "true" : "false";
    static int Find(int? x = null) => x ?? -1;
    static T? Nothing<T>() where T : unmanaged => null;
    static T Or<T>(T? value, T other) where T : unmanaged => value ?? other;

    static string Kind(int? n)
    {
        if (n is null) { return "none"; }
        if (n is 5) { return "five"; }
        if (n is > 10 and < 20) { return "teen"; }
        if (n is < 0 or > 100) { return "far"; }
        if (n is not int k) { return "?"; }
        return "other " + k;
    }

    static int Main()
    {
        int? x = null;
        Console.WriteLine($"{x.HasValue} {x == null} {x != null} {x.GetValueOrDefault()} {x.GetValueOrDefault(4)}");
        x = 3;
        Console.WriteLine($"{x.HasValue} {x.Value} {(int)x} {x == 3} {3 == x} {x != 3} {x > 2} {x < 2}");
        int? y = null;
        Console.WriteLine($"{Show(x + y)} {Show(x + 1)} {Show(x * x)} {Show(-x)} {Show(~y)} {Show(x << 2)} {Show(y / 0)}");
        Console.WriteLine($"{x < y} {x >= y} {y <= y} {y == y} {x == y} {x != y}");
        long? w = x;
        double? d = w;
        w += x;
        d /= 2;
        Console.WriteLine($"{w.Value} {d.Value == 1.5} {(byte)w}");
        x++; ++x; y++; x -= 1; y -= 1; x <<= 1;
        Console.WriteLine($"{Show(x)} {Show(y)} {Show(x++)} {Show(--x)}");
        byte? small = 255;
        small++;
        short? s = (short?)small;
        Console.WriteLine($"{small.Value} {s.Value}");

        Console.WriteLine($"{Null() ?? Loud(1)} {x ?? Loud(2)} {Show(y ?? x)} {y ?? 1L}");
        y ??= Loud(9);
        y ??= Loud(10);
        int now = y ??= 11;
        Console.WriteLine(now);
        var box = new Box();
        box.Size ??= 4;
        box.N ??= 5;
        box.N ??= 6;
        box.N += 1;
        Console.WriteLine($"{box.Size!.Value} {Show(box.N)} {box.Weight == null} {box.Tag == null}");
        box.Tag = ("tag", 1);
        box.Weight = 1;
        Console.WriteLine($"{box.Tag.Value.Item1} {box.Weight * 2 == 2}");
        if (box.Tag is { } tag) { Console.WriteLine(tag.Item1 + tag.Item2); }

        bool? yes = true, no = false, unknown = null;
        Console.WriteLine($"{ShowBool(yes & unknown)} {ShowBool(no & unknown)} {ShowBool(unknown & no)} {ShowBool(yes | unknown)} {ShowBool(unknown | no)} {ShowBool(unknown | unknown)} {ShowBool(yes & yes)} {ShowBool(no | no)} {ShowBool(!unknown)} {ShowBool(!no)} {ShowBool(yes ^ unknown)} {ShowBool(yes ^ no)}");
        unknown &= false;
        Console.WriteLine(ShowBool(unknown));
        Color? color = Color.Green;
        Console.WriteLine($"{color == Color.Green} {color is Color.Blue} {color > Color.Red}");
        double? nan = double.NaN;
        Console.WriteLine($"{nan == nan} {nan != nan} {nan < 1}");

        var point = new Point();
        Console.WriteLine($"{point.Y is null} {point.Y ?? 7}");
        point.Y = 2;
        Point? p = point;
        Console.WriteLine($"{p.Value.Y!.Value} {p is { } q} {p.HasValue}");
        var list = new List<int?> { 1, null, 3 };
        list.Add(x);
        int sum = 0;
        foreach (var item in list) { sum += item ?? 100; }
        Console.WriteLine($"{sum} {list.Contains(null)} {list.IndexOf(3)} {list.Contains(8)}");
        int?[] array = new int?[3];
        array[1] = 5;
        array[1]++;
        Console.WriteLine($"{array[0] is null} {array[1]!.Value} {array[2] is int}");
        Console.WriteLine($"{Kind(null)} {Kind(5)} {Kind(12)} {Kind(-1)} {Kind(101)} {Kind(7)}");
        Console.WriteLine($"{Find()} {Find(3)} {Nothing<double>() == null} {Or<double>(2.5, 1) == 2.5} {Or(null, 77)}");
        Console.WriteLine($"{Show(Parse(""))} {Show(Parse("abc"))}");
        for (int? i = 0; i < 3; i++) { Console.Write(i.Value); }
        while (Parse("") is int never) { Console.Write(never); }
        Console.WriteLine();
        return x is int code ? code + 10 : 1;
    }
}
