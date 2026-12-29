using System; using System.Collections.Generic;
sealed class P : IComparable<P> { public int K; public int Id; public int Mode; public P(int k, int id, int mode) { K = k; Id = id; Mode = mode; }
 public int CompareTo(P? o) { if (o == null) { return 1; } Console.Write($"{Id}:{o.Id} "); if (Mode == 0) { return K.CompareTo(o.K); } if (Mode == 1) { return (K * 31 + o.K * 17) % 3 - 1; } if (Mode == 2) { return -1; } if (Mode == 3) { return 1; } return (Id * o.Id) % 2 == 0 ? -1 : 1; } }
static class Program { static void Main() { int seed = 11;
 for (int mode = 0; mode < 5; mode++) { for (int range = 7; range < 40; range *= 5) {
  var s = new SortedSet<P>(); var d = new SortedDictionary<P, string>(); var q = new PriorityQueue<int, P>();
  for (int i = 0; i < 45; i++) { seed = seed * 1103515245 + 12345; int k = ((seed >> 16) & 255) % range; int op = (seed >> 8) & 7;
   if (op < 5) { Console.WriteLine(s.Add(new P(k, i, mode))); d[new P(k, i, mode)] = $"v{i}"; q.Enqueue(i, new P(k, i, mode)); }
   else { Console.WriteLine(s.Remove(new P(k, i, mode))); Console.WriteLine(d.Remove(new P(k, i, mode))); if (q.Count > 0) { Console.WriteLine(q.Dequeue()); } }
   Console.WriteLine(s.Contains(new P(k + 1, i, mode))); Console.WriteLine(d.ContainsKey(new P(k + 1, i, mode)));
   if (op == 1) { Console.WriteLine(q.EnqueueDequeue(i + 1000, new P(k, i, mode))); Console.WriteLine(q.DequeueEnqueue(i + 2000, new P(k, i, mode))); } }
  foreach (var p in s) { Console.Write($"{p.K}/{p.Id} "); } Console.WriteLine(s.Count); foreach (var (k, v) in d) { Console.Write($"{k.Id}={v} "); } Console.WriteLine(d.Count);
  while (q.TryDequeue(out int e, out P? p)) { Console.Write($"{e},{(p == null ? -1 : p.K)} "); } Console.WriteLine(q.Count);
  var min = s.Min; Console.WriteLine(min == null ? -1 : min.Id); if (mode == 0) { Console.WriteLine(s.Count == 0 ? -1 : s.Max!.K); }
  s.Clear(); Console.WriteLine(s.Min == null); foreach (var p in s) { Console.WriteLine(p.K); } Console.WriteLine(s.Add(new P(1, 1, mode))); } }
 var w = new SortedDictionary<string, int>(); foreach (var c in "the quick brown fox jumps over the lazy dog") { string t = $"{c}{c}"; if (w.TryGetValue(t, out int n)) { w[t] = n + 1; } else { w.Add(t, 1); } w["zz"] = w.Count; } foreach (var p in w) { Console.Write($"{p.Key}{p.Value} "); } foreach (var k in w.Keys) { Console.Write(k); } foreach (var v in w.Values) { Console.Write(v); }
 var pq = new PriorityQueue<P, double>(); Console.WriteLine(pq.EnsureCapacity(3)); for (int i = 0; i < 20; i++) { pq.Enqueue(new P(i, i, 0), i % 3 * 0.5); } Console.WriteLine(pq.Peek().K); while (pq.TryDequeue(out var e, out double pr)) { Console.Write($"{e.K} "); if (pr > 0.7) { break; } } pq.Clear(); Console.WriteLine(pq.Count); Console.WriteLine(new SortedSet<int>().Min);
 } }
