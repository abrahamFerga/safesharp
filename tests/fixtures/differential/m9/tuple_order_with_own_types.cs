using System; using System.Collections.Generic; using SafeSharp;
readonly struct K : IComparable<K>, IEquatable<K> { public readonly int A; public readonly string? S; public K(int a, string? s) { A = a; S = s; } public int CompareTo(K o) => A.CompareTo(o.A); public bool Equals(K o) => A == o.A && S == o.S; public override int GetHashCode() => HashCode.Combine(A, S); }
sealed class I : IComparable<I> { public int V; public I(int v) { V = v; } public int CompareTo(I? o) => o == null ? 1 : V.CompareTo(o.V); }
static class Program {
  static void Main() {
    var l = new List<(K, int?)> { (new K(2, "x"), 1), (new K(1, null), null), (new K(1, "z"), 5), (new K(1, null), 0) }; l.Sort(); foreach (var (k, n) in l) { Console.WriteLine($"{k.A}{k.S ?? "-"}{n ?? -1}"); }
    l.Sort((x, y) => (y.Item2, y.Item1).CompareTo((x.Item2, x.Item1))); foreach (var (k, n) in l) { Console.WriteLine($"{k.A}{k.S ?? "-"}{n ?? -1}"); }
    var o = new List<I?> { new I(3), null, new I(1), null, new I(2) }; o.Sort(); foreach (var i in o) { Console.Write(i == null ? "-" : i.V.ToString()); } Console.WriteLine();
    o.Sort((x, y) => (x == null ? 99 : x.V) - (y == null ? 99 : y.V)); foreach (var i in o) { Console.Write(i == null ? "-" : i.V.ToString()); } Console.WriteLine();
    var q = new List<int?>(); for (int i = 0; i < 60; i++) { q.Add(i % 7 == 0 ? null : i * 37 % 41); } q.Sort(); foreach (int? x in q) { Console.Write($"{x ?? -1} "); } Console.WriteLine();
    var h = new HashCode(); h.Add(1); h.Add((string?)null); Console.WriteLine(h.ToHashCode() == HashCode.Combine(1, (string?)null));
    string[] names = { "b", "B", "a" }; Array.Sort(names, StringComparer.Ordinal); Console.WriteLine(string.Join(",", names));
  } }
