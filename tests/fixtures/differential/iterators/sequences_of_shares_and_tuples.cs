using System;
using System.Collections.Generic;
using SafeSharp;

record struct Pair(int A, string? B);
sealed class Box { public int V; public Box(int v) { V = v; } }

sealed class Store
{
    private readonly List<Shared<Box>> _shares = new List<Shared<Box>>();
    public void Add(Shared<Box> share) { _shares.Add(share); }
    public IEnumerable<Shared<Box>> All() { foreach (var s in _shares) yield return s; }
    public IEnumerable<Shared<Box>> Twice() { foreach (var s in All()) { yield return s; yield return s; } }
}

static class Program
{
    static IEnumerable<(int, int)> Pairs(int n) { for (int i = 0; i < n; i++) yield return (i, i * i); }
    static IEnumerable<(string? Name, int? Value)> Named() { yield return ("a", 1); yield return ("b" + "c", null); }
    static IEnumerable<Pair> Records(int n) { for (int i = 0; i < n; i++) yield return new Pair(i, $"r{i}"); }
    static IEnumerable<int?> Maybe(int n) { for (int i = 0; i < n; i++) yield return i % 2 == 0 ? i : null; }
    static IEnumerable<T> Same<T>(IEnumerable<T> s) { foreach (var x in s) yield return x; }
    static IEnumerable<Shared<Box>> New(int n) { for (int i = 0; i < n; i++) yield return new Shared<Box>(new Box(i)); }
    static IEnumerable<string?> Texts() { yield return "x"; yield return null; }

    static int Main()
    {
        foreach (var (a, b) in Pairs(3)) Console.WriteLine($"{a} {b}");
        foreach (var (a, b) in Same(Pairs(3))) { if (a == 1) continue; Console.WriteLine($"{a} {b}"); }
        foreach (var (name, value) in Named()) Console.WriteLine($"{name} {value ?? -1}");
        foreach (var p in Named()) Console.WriteLine($"{p.Name} {p.Value.HasValue}");
        foreach (var (n, t) in Records(2)) Console.WriteLine($"{n} {t}");
        foreach (var r in Same(Records(2))) Console.WriteLine(r.B);
        foreach (var m in Same(Maybe(4))) Console.WriteLine(m is int v ? v : -1);
        foreach (int? m in Maybe(3)) Console.WriteLine(m.GetValueOrDefault(9));
        foreach (var t in Same(Texts())) Console.WriteLine(t ?? "null");

        var store = new Store();
        store.Add(new Shared<Box>(new Box(4)));
        store.Add(new Shared<Box>(new Box(6)));
        var kept = new List<Shared<Box>>();
        foreach (var s in store.Twice()) { if (s.Value.V == 6) break; kept.Add(s); Console.WriteLine(s.Value.V); }
        foreach (var s in New(3)) { if (s.Value.V == 1) continue; kept.Add(s); }
        int sum = 0;
        foreach (var s in Same(kept)) sum += s.Value.V;
        Console.WriteLine(sum + kept.Count);
        var d = new Dictionary<string, (int, string?)> { ["k"] = (1, "one") };
        foreach (var (key, (number, text)) in d) Console.WriteLine($"{key} {number} {text}");
        var l = new List<(int, string?)> { (1, "p"), (2, "q") };
        foreach (var (number, text) in Same(l)) Console.WriteLine($"{number} {text}");
        return 0;
    }
}
