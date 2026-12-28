using System; using System.Collections.Generic;
sealed class P : IComparable<P>, IEquatable<P> { public int K; public int Id;
 public P(int k, int id) { K = k; Id = id; }
 public int CompareTo(P? o) { Console.WriteLine($"c{Id}"); if (o == null) { return 1; } Console.WriteLine(o.Id); return K.CompareTo(o.K); }
 public bool Equals(P? o) { Console.WriteLine($"e{Id}"); return o != null && K == o.K; }
 public override bool Equals(object? o) => o is P p && Equals(p);
 public override int GetHashCode() { Console.WriteLine($"h{Id}"); return HashCode.Combine(K); } }
struct S : IComparable<S>, IEquatable<S> { public int K; public int Id; public string? Name;
 public int CompareTo(S o) { Console.WriteLine($"c{Id}:{o.Id}{o.Name}"); return K.CompareTo(o.K); }
 public bool Equals(S o) { Console.WriteLine($"e{Id}:{o.Id}"); return K == o.K; }
 public override bool Equals(object? o) => false;
 public override int GetHashCode() => K / 2; }
static class Program {




 static bool Same<T>(T a, T b) where T : IEquatable<T> => a.Equals(b);
 static int Order<T>(T a, T b) where T : IComparable<T> => a.CompareTo(b);
 static void Main() {
  var l = new List<P>(); int seed = 7; for (int i = 0; i < 100; i++) { seed = seed * 1103515245 + 12345; l.Add(new P((seed >> 16) & 15, i)); }
  l.Sort(); foreach (var p in l) { Console.WriteLine($"{p.K} {p.Id}"); }
  var q = new P(3, 1000); Console.WriteLine(l.Contains(q)); Console.WriteLine(l.IndexOf(q)); Console.WriteLine(l.LastIndexOf(q)); Console.WriteLine(l.BinarySearch(q)); Console.WriteLine(l.Remove(q)); Console.WriteLine(q.K);
  Console.WriteLine(l.Contains(l[3]));
  var s = new List<S>(); for (int i = 0; i < 40; i++) { seed = seed * 1103515245 + 12345; s.Add(new S { K = (seed >> 16) & 15, Id = i, Name = $"n{i}" }); }
  s.Sort(); foreach (var p in s) { Console.WriteLine($"{p.K} {p.Id} {p.Name}"); } Console.WriteLine(s.IndexOf(new S { K = 4 }));
  var d = new Dictionary<S, int>(); foreach (var p in s) { d[p] = p.Id; } foreach (var (k, v) in d) { Console.WriteLine($"{k.Id} {v} {k.K}"); } Console.WriteLine(d.Remove(new S { K = 3 })); Console.WriteLine(d.ContainsKey(new S { K = 3 }));
  var h = new HashSet<S>(); foreach (var p in s) { h.Add(p); } Console.WriteLine(h.Count);
  Console.WriteLine(Same(5, 5)); Console.WriteLine(Same("a", "b")); Console.WriteLine(Order("a", "c")); Console.WriteLine(Order(3, 4)); Console.WriteLine(Order(new P(1, 5), new P(2, 6))); Console.WriteLine(Order(2.5, double.NaN)); Console.WriteLine(Same(double.NaN, double.NaN));
  Console.WriteLine(5.CompareTo(7)); Console.WriteLine("abc".CompareTo("ab")); Console.WriteLine('a'.CompareTo('c')); Console.WriteLine(true.CompareTo(false)); Console.WriteLine("x".CompareTo(null)); Console.WriteLine((-7L).GetHashCode()); Console.WriteLine('a'.GetHashCode()); Console.WriteLine(3.Equals(3)); Console.WriteLine(q.CompareTo(null)); Console.WriteLine(q.CompareTo(new P(1,2)));
  var names = new List<string> { "b", "a", "\ud801", "\uffff", "", "ab", "A" }; names.Sort(); foreach (var n in names) { Console.WriteLine(n.Length); } Console.WriteLine(names.BinarySearch("ab"));
  var f = new List<double> { 1, double.NaN, -0.0, 0.0, -5, double.NaN, 3 }; f.Sort(); Console.WriteLine(f.BinarySearch(3)); Console.WriteLine(1 / f[3] > 0); Console.WriteLine(1 / f[4] > 0);
 } }
