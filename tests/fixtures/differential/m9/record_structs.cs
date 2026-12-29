using System;
using System.Collections.Generic;

record struct P(int X, int Y);
readonly record struct Name(string? First, string? Last)
{
    public int Length => (First ?? "").Length + (Last ?? "").Length;
    public static Name Of(string text) => new Name(text, null);
}
record struct Mixed(double Value, P Where)
{
    public int Extra = 3;
    public int Double { get; set; } = Where.X * 2;
    public void Move() { Where = Where with { X = Where.X + 1 }; }
}
record struct Plain { public int A; public bool B = false; public Plain() { A = 0; } }
record struct Pair<T>(T A, T B) where T : unmanaged;
sealed class Node { public int Value; }
record struct Link(Node? Target, int Weight);
struct S { public int A; public string? B; }
interface IArea { int Area(); }
readonly record struct Rect(int W, int H) : IArea { public int Area() => W * H; }

static class Program
{
    static int AreaOf<T>(T shape) where T : IArea => shape.Area();

    static int Main()
    {
        var p = new P(1, 2);
        var q = p with { Y = 5 };
        p.X++;
        Console.WriteLine($"{p.X} {p.Y} {q.X} {q.Y} {p == q} {p != q} {p == new P(2, 2)} {p.Equals(q with { X = 2, Y = 2 })}");
        var (x, y) = q;
        Console.WriteLine($"{x} {y} {default(P) == new P()}");
        var name = new Name("Ada", "Lovelace");
        var other = name with { Last = null };
        Console.WriteLine($"{name.Length} {other.Length} {name == other} {other == Name.Of("Ada")} {other.Last == null}");
        var (first, last) = name;
        Console.WriteLine(first + last);
        var m = new Mixed(double.NaN, p);
        var n = m;
        Console.WriteLine($"{m == n} {m.Extra} {m.Double}");
        n.Move();
        Console.WriteLine($"{m == n} {n.Where.X} {m.Where.X}");
        var plain = new Plain { A = 1 };
        Console.WriteLine($"{plain == default} {plain == plain with { }}");
        Console.WriteLine($"{new Pair<int>(1, 2) == new Pair<int>(1, 2)} {new Pair<long>(1, 2).B}");

        var link = new Link(new Node { Value = 4 }, 1);
        link.Target!.Value++;
        var moved = link with { Weight = 9 };
        var (target, weight) = moved;
        Console.WriteLine($"{target!.Value} {weight}");

        var s = new S { A = 1, B = "b" };
        var t = s with { A = 2 };
        Console.WriteLine($"{t.A} {t.B} {s.A}");
        var set = new HashSet<P> { p, q, p };
        var map = new Dictionary<(string, int), P>();
        map[("a", 1)] = p;
        map[("a", 2)] = q;
        map[("a", 1)] = q;
        Console.WriteLine($"{set.Count} {set.Contains(new P(1, 5))} {map.Count} {map[("a", 1)].Y} {map.ContainsKey(("b", 1))}");
        foreach (var ((key, number), (px, py)) in new List<((string, int), P)> { (("k", 1), p) }) { Console.WriteLine($"{key} {number} {px} {py}"); }
        foreach (var (px, _) in set) { Console.Write(px); }
        Console.WriteLine();
        var rect = new Rect(2, 3);
        Console.WriteLine(AreaOf(rect));
        return 0;
    }
}
