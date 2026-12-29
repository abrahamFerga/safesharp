using System; using System.Collections.Generic; using SafeSharp;
sealed class Item { public string Name; public int Age; public Item(string n, int a) { Name = n; Age = a; } }
static class Program {
  static int Apply(Func<int, int> f, int x) => f(x);
  static T Pick<T>(in T a, Func<T, T> f) where T : unmanaged => f(a);
  static void Main() {
    (int a, string s) t = (1, "x"); int? n = null;
    Action<int> add = d => { t.a += d; t.s += d.ToString(); n = (n ?? 0) + d; };
    add(3); add(4); Console.WriteLine($"{t.a} {t.s} {n ?? -1}");
    var l = new List<(int, string)> { (3, "c"), (1, "z"), (3, "a"), (2, "q") };
    l.Sort((x, y) => x.Item1 != y.Item1 ? y.Item1 - x.Item1 : string.CompareOrdinal(x.Item2, y.Item2));
    foreach (var (k, v) in l) { Console.WriteLine($"{k}{v}"); }
    l.Sort(); foreach (var (k, v) in l) { Console.WriteLine($"{k}{v}"); }
    Func<(int, int), (int, int)> swap = p => (p.Item2, p.Item1); var (g, h) = swap((5, 6)); Console.WriteLine($"{g} {h}");
    Func<int?, int?> inc = v => v + 1; Console.WriteLine(inc(null) is null); Console.WriteLine(inc(4) ?? 0);
    int x0 = 4; Console.WriteLine(Pick(in x0, v => v * 9));
    int x1 = 1, x2 = 2; Action sw = () => (x1, x2) = (x2, x1); sw(); Console.WriteLine($"{x1} {x2}");
  } }
