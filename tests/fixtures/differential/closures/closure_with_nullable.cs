using System; using System.Collections.Generic; using SafeSharp;
interface IShape { int Area(); }
sealed class Sq : IShape { public int S; public Sq(int s) { S = s; } public int Area() => S * S; }
sealed class Res : IDisposable { public int N; public Res(int n) { N = n; } public void Dispose() { Console.WriteLine($"close {N}"); } }
static class Program {
  static void Twice(Action<int> f) { f(1); f(2); }
  static (int, int) MinMax(List<int> l, Func<int, int> key) { (int min, int max) r = (int.MaxValue, int.MinValue); foreach (int x in l) { int k = key(x); r = (Math.Min(r.min, k), Math.Max(r.max, k)); } return r; }
  static long? Div(long a, long b) => b == 0 ? null : a / b;
  static void Main() {
    int m = 3; var (lo, hi) = MinMax(new List<int> { 4, -2, 9 }, x => x * m); Console.WriteLine($"{lo} {hi}");
    (IShape? s, int n) p = (new Sq(2), 1); Twice(i => { p.n += p.s!.Area() * i; p = (new Sq(i + 5), p.n); }); Console.WriteLine($"{p.s!.Area()} {p.n}");
    using (var r = new Res(1)) { Twice(i => { (r.N, m) = (r.N + i, m + 1); }); Console.WriteLine(m); }
    int[] a = { 5, 6, 7 }; Twice(i => (a[0], a[i]) = (a[i], a[0])); Console.WriteLine($"{a[0]}{a[1]}{a[2]}");
    var l = new List<string> { "a", "b", "c" }; Twice(i => (l[0], l[i]) = (l[i], l[0])); Console.WriteLine(string.Join(",", l));
    long? sum = 0; Twice(i => { checked { sum += Div(10, i - 1) ?? 100; } }); Console.WriteLine(sum ?? -1);
    Func<int?, string> say = v => v is null ? "none" : v.Value.ToString(); Console.WriteLine(say(null) + say(8));
    (int, int) k = (1, 2); Func<(int, int), bool> same = q => q == k; Console.WriteLine($"{same((1, 2))} {same((2, 1))}");
  } }
