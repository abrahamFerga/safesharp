using System;

sealed class Item { public int V; public Item(int v) { V = v; } }
static class Q { public static string? S(int i) { if (i > 0) { return "s" + i; } return null; } }

static class Program
{
    static void Main()
    {
        string? s = null; var t = (1, s) with { Item1 = 2 }; Console.WriteLine($"{t.Item1} {t.Item2 == null}");
        string? u = "a" + 1; var v = (1, u) with { Item1 = 3 }; Console.WriteLine($"{v.Item1} {v.Item2}");
        Item? n = null; var w = (1, n) with { Item1 = 2 }; Console.WriteLine($"{w.Item1} {w.Item2 == null}"); var x = (1, new Item(4)) with { Item1 = 2 }; Console.WriteLine($"{x.Item1} {x.Item2.V}");
        (int, string?) y = (1, (string?)null) with { Item1 = 5 }; Console.WriteLine($"{y.Item1} {y.Item2 == null}"); int? z = null; var a = (z, 1) with { Item2 = 7 }; Console.WriteLine($"{a.Item1 == null} {a.Item2}");
        var b = (1, Q.S(0)) with { Item1 = 2 }; Console.WriteLine($"{b.Item1} {b.Item2 ?? "none"}"); var c = ((1, Q.S(1)), Q.S(0)) with { Item2 = "x" }; Console.WriteLine($"{c.Item1.Item2} {c.Item2}");
        var (d, e) = (b, (1, b)); Console.WriteLine($"{d.Item1} {e.Item2.Item2 == null}");
    }
}
