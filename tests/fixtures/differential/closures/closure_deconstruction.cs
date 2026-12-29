using System; using System.Collections.Generic; using SafeSharp;
struct Pair { public int A; public int B { get; set; } public void Swap() { (A, B) = (B, A); } public void Set(int x) { (A, _) = (x, 0); } }
sealed class Holder {
  public readonly Pair Fixed = new Pair { A = 1, B = 2 }; private Pair _p = new Pair { A = 3, B = 4 }; private int _n; public string S = "s"; public int P { get; set; } private int _q;
  public int Q { get => _q; set { Console.WriteLine($"set {value}"); _q = value; } }
  private void Do(Action a) { a(); a(); }
  public void Run() {
    Fixed.Swap(); Console.WriteLine($"{Fixed.A}{Fixed.B}"); _p.Swap(); Console.WriteLine($"{_p.A}{_p.B}");
    Action x = () => (_p.A, _n) = (_n + 1, _p.A); x(); x(); Console.WriteLine($"{_p.A} {_n}");
    Action y = () => { (P, S) = (P + 1, S + "!"); (Q, _p.B) = (P * 2, 9); }; y(); y(); Console.WriteLine($"{P} {S} {Q} {_p.B}");
    Pair local = new Pair { A = 7, B = 8 }; Action z = () => { local.Swap(); (local.A, local.B) = (local.B * 2, local.A); }; z(); z(); Console.WriteLine($"{local.A} {local.B}");
    (Pair p, int n) t = (local, 5); Action w = () => { t.p.Swap(); ((t.p.A, _), t.n) = ((t.n, 1), t.p.A); }; w(); w(); Console.WriteLine($"{t.p.A} {t.p.B} {t.n}");
  } }
sealed class N { public int V; public N? Next; public N(int v, N? n) { V = v; Next = n; } public void Deconstruct(out int v, out int d) { v = V; d = V * 2; } }
static class Program {
  static int Sum(in N first, Func<int, int> f) { int s = 0; foreach (int i in new List<int> { 1, 2 }) { { var (v, d) = first; s += f(v + d * i); } } return s; }
  static void Main() {
    new Holder().Run(); var n = new N(3, null); int calls = 0; Console.WriteLine(Sum(in n, v => { (calls, v) = (calls + 1, v * 2); return v; })); Console.WriteLine(calls);
    (string? a, int? b) o = (null, null); Action<string?, int?> put = (a, b) => { o = (a ?? o.a, b ?? o.b); }; put("x", null); put(null, 4); Console.WriteLine($"{o.a} {o.b ?? 0} {o == ("x", 4)}");
    var words = new List<(string w, int n)>(); Action<string> count = s => { for (int i = 0; i < words.Count; i++) { if (words[i].w == s) { words[i] = words[i] with { n = words[i].n + 1 }; return; } } words.Add((s, 1)); };
    count("b"); count("a"); count("b"); words.Sort((x, y) => (y.n, x.w).CompareTo((x.n, y.w))); foreach (var (w, c) in words) { Console.WriteLine($"{w}{c}"); }
  } }
