using System; using System.Collections.Generic;
sealed class P : IComparable<P>, IEquatable<P> { public int K; public int Id; public int Mode;
 public P(int k, int id, int mode) { K = k; Id = id; Mode = mode; }
 public int CompareTo(P? o) { if (o == null) { Console.Write($"{Id}n "); return Mode == 2 ? -1 : 1; } Console.Write($"{Id}:{o.Id} ");
  if (Mode == 0) { return K.CompareTo(o.K); } if (Mode == 1) { return (K * 31 + o.K * 17) % 3 - 1; } if (Mode == 2) { return -1; } if (Mode == 3) { return 1; } if (Mode == 5) { return Id.CompareTo(o.Id); } return 0; }
 public bool Equals(P? o) { Console.Write($"{Id}e "); return o != null && (Mode == 1 ? (K + o.K) % 3 == 0 : K == o.K); }
 public override int GetHashCode() { Console.Write($"{Id}h "); return Mode == 1 ? Id % 3 : Mode == 2 ? 0 : K; } }
static class Program {
 static void Main() {
  int seed = 7;
  for (int mode = 0; mode < 6; mode++) { for (int n = 0; n < 50; n += n < 5 ? 1 : 11) { for (int nulls = 0; nulls < 2; nulls++) {
   var l = new List<P?>(); for (int i = 0; i < n; i++) { seed = seed * 1103515245 + 12345; int k = (seed >> 16) & 15; if (nulls == 1 && k < 4) { l.Add(null); } else { l.Add(new P(k, i, mode)); } }
   l.Sort(); Console.WriteLine(); foreach (var p in l) { if (p == null) { Console.Write("- "); } else { Console.Write($"{p.Id} "); } } Console.WriteLine();
   if (nulls == 0) { var q = new P(5, 999, mode); Console.WriteLine(l.BinarySearch(q)); Console.WriteLine(l.IndexOf(q)); Console.WriteLine(l.LastIndexOf(q)); Console.WriteLine(l.IndexOf(null)); Console.WriteLine(l.Remove(q)); Console.WriteLine(l.Count); }
   else { var q = new P(5, 999, mode); Console.WriteLine(l.IndexOf(q)); Console.WriteLine(l.LastIndexOf(null)); Console.WriteLine(l.BinarySearch(null)); }
  } } }
  // Quadratic input for the median of three.
  var k3 = new List<P?>(); int m = 90; for (int i = 0; i < m; i++) { k3.Add(new P(i % 2 == 0 ? (i < m / 2 ? i + 1 : (i - m / 2) * 2) : (i < m / 2 ? m / 2 + i : i), i, i % 7 == 0 ? 1 : 0)); } k3.Sort(); Console.WriteLine(); foreach (var p in k3) { Console.Write($"{p!.Id} "); }
 } }
