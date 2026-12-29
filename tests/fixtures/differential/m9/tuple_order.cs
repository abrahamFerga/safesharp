using System;
using System.Collections.Generic;

enum E { B = 2, A = 1 }
readonly struct Own : IComparable<Own> { public readonly int A; public Own(int a) { A = a; } public int CompareTo(Own o) => o.A.CompareTo(A); }
static class Q
{
    public static T Max<T>(T a, T b) where T : IComparable<T> => a.CompareTo(b) < 0 ? b : a;
    public static (int, int) Set(ref (int, int) t) { t = (9, 9); return (8, 9); }
    public static string N(int? x) => x is { } v ? v.ToString() : "null";
}

static class Program
{
    static void Main()
    {
        var l = new List<(int, int)> { (2, 1), (1, 2), (1, 1), (0, 9) }; l.Sort(); foreach (var (a, b) in l) { Console.Write($"{a}{b} "); } Console.WriteLine($"{l.BinarySearch((1, 2))}");
        var m = new List<(string?, int?)> { ("b", 1), (null, 2), ("b", null), ("a", 3), (null, null) }; m.Sort(); foreach (var (a, b) in m) { Console.Write($"{a ?? "-"}{Q.N(b)} "); } Console.WriteLine();
        var n = new List<int?> { 3, null, 1, null, 2 }; n.Sort(); foreach (var x in n) { Console.Write(Q.N(x) + " "); } Console.WriteLine($"{n.BinarySearch(2)} {n.BinarySearch(null) < 2}");
        var o = new List<(Own, E)> { (new Own(1), E.B), (new Own(2), E.B), (new Own(2), E.A) }; o.Sort(); foreach (var (a, b) in o) { Console.Write($"{a.A}{(int)b} "); } Console.WriteLine();
        var s = new SortedDictionary<(int, (char, double)), int>(); s[(1, ('b', 2.5))] = 1; s[(1, ('a', double.NaN))] = 2; s[(1, ('b', double.NaN))] = 3; s[(0, ('z', 0))] = 4; foreach (var (k, v) in s) { Console.Write(v); } Console.WriteLine();
        Console.WriteLine($"{(1, 2).CompareTo((1, 3))} {(1, 'a').CompareTo((1, 'd'))} {("b", 3).CompareTo(("a", 9))} {(1, 2).Equals((1, 2))} {(1, double.NaN).Equals((1, double.NaN))} {Q.Max((1, 2), (1, 3)).Item2}");
        var p = new PriorityQueue<int, (int, string)>(); p.Enqueue(1, (2, "a")); p.Enqueue(2, (1, "b")); p.Enqueue(3, (1, "a")); while (p.Count > 0) { Console.Write(p.Dequeue()); } Console.WriteLine();
        var arr = new (long, bool)[] { (3, true), (3, false), (-1, true) }; Array.Sort(arr); Console.WriteLine($"{arr[0].Item1} {arr[1].Item2}"); var ss = new SortedSet<(int, int)> { (2, 1), (1, 5), (2, 1) }; Console.WriteLine($"{ss.Count} {ss.Min.Item1}");
        var t = (1, 2); Console.WriteLine(t.CompareTo(Q.Set(ref t))); t = (1, 2); Console.WriteLine(t.Equals(Q.Set(ref t)));
    }
}
