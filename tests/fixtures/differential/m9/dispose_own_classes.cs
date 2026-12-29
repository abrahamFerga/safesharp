using System; using System.Collections.Generic;
sealed class R : IDisposable { private readonly string _name; private List<int> _log; public int N; private E? _e;
 public R(string name) { _name = name; _log = new List<int>(); N = 0; Console.WriteLine($"open {name}"); }
 public void Add(int x) { _log.Add(x); N += x; }
 public void Hold(int v) { _e = new E { V = v }; }
 public void Dispose() { _log.Add(-1); N = -N; Console.WriteLine($"dispose {_name} {N} {_log.Count} {(_e == null ? 0 : _e.V)}"); if (_log.Count > 2) { return; } _log.Clear(); Console.WriteLine("short"); } }
sealed class E { public int V; }
sealed class G<T> : IDisposable where T : unmanaged { public T V; public void Dispose() { Console.WriteLine($"generic {Count()}"); } private int Count() => 5; }
sealed class Quiet : IDisposable { public void Dispose() { } }
static class Program {
 static R Make(string n, bool b) { var r = new R(n); if (b) { r.Add(100); } return r; }
 static R? Maybe(int i) { if (i % 2 == 0) { return null; } return new R($"maybe{i}"); }
 static void Use(ref R r, int x) { r.Add(x); if (x > 5) { return; } r.Add(1); }
 static int See(in R r) => r.N;
 static int Early(int k) { using var a = new R("a"); if (k == 0) { return See(in a); } using var b = Make("b", k > 1); b.Add(k); if (k == 1) { return See(in b); }
  using (var c = new R("c")) { c.Hold(k); if (k == 2) { return c.N; } c.Add(9); } Console.WriteLine("after c"); return a.N + b.N; }
 static R Give() { using var x = new R("x"); var y = new R("y"); y.Add(See(in x)); return y; }
 static string Text() { using var t = new R("t"); t.Add(3); return $"{t.N}"; }
 static int Main() {
  for (int k = 0; k < 4; k++) { Console.WriteLine(Early(k)); }
  for (int i = 0; i < 6; i++) { using var m = Maybe(i); if (m == null) { Console.WriteLine("null"); continue; } using R inner = new R("inner"); var pass = new R("pass"); Use(ref pass, i); using var pass2 = pass; if (i == 3) { continue; } m.Add(i); if (i == 5) { break; } }
  using (var g = Give()) { Console.WriteLine(g.N); }
  Console.WriteLine(Text()); using var q = new G<int> { V = 3 }; using var z = new Quiet();
  using (R? n = null) { Console.WriteLine("n"); }
  using (var p1 = new R("p1")) using (var p2 = new R("p2")) { p2.Add(p1.N); }
  while (true) { using var w = new R("w"); if (w.N == 0) { try1(); break; } }
  switch (q.V) { case 3: { using var s = new R("s"); break; } default: break; }
  return 3; } static void try1() { } }
