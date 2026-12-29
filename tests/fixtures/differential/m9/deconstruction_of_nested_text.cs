using System;

sealed class Item { public int V; public Item(int v) { V = v; } }
sealed class C { public (string?, int) F; public (string?, int) P { get; set; } private int _k; public (string?, int) G { get => ("g" + _k, _k); set { _k = value.Item2; } } }
static class Q { public static string? S(int i) { if (i > 0) { return "s" + i; } return null; } }

static class Program
{
    static void Main()
    {
        var (a, t) = (1, (Q.S(1), 2)); Console.WriteLine($"{a} {t.Item1} {t.Item2}"); var c = new C(); var (b, u) = (1, (c.P, 2)); Console.WriteLine($"{b} {u.Item1.Item1 == null}");
        string? s = null; (int d, (string?, int) e) = (1, (s, 2)); Console.WriteLine($"{d} {e.Item1 == null}"); (int f, (string?, int) g) = (1, (null, 2)); Console.WriteLine($"{f} {g.Item1 == null} {g.Item2}");
        int x; (x, var h) = (1, ((Q.S(0), 5), "a" + 1)); Console.WriteLine(h.Item2 + h.Item1.Item2); s = "x" + a;
        (c.F, c.P, c.G, _) = ((s, 1), (s + "y", 2), (null, 7), (s, 1)); Console.WriteLine($"{c.F.Item1} {c.P.Item1} {c.G.Item1}");
        var (i, j) = (1, (s, new Item(3))); Console.WriteLine($"{j.Item1} {j.Item2.V}"); (int, long) w; (w, _) = ((1, 2), 3); Console.WriteLine(w.Item2);
    }
}
