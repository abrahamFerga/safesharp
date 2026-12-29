using System;
using System.Collections.Generic;

sealed class D { public int A; public int B; public D(int a, int b) { A = a; B = b; } public void Deconstruct(out int a, out int b) { a = A; b = B; A++; } }
sealed class R { public int A; public int B; public R(int a, int b) { A = a; B = b; } public void Deconstruct(out int a, out int b) { a = A; b = B; } }
sealed class Q
{
    private D _d = new D(1, 2);
    private R _r = new R(1, 2);
    public D Get() => _d;
    public int Read() { var ((a, b), k) = (_r, 1); return a + b + k; }
    public static int Of(in Q q) => q.Read();
    public void Go() { var (a, b) = Get(); (a, b) = Get(); Action f = () => { var ((c, d), k) = (_d, 1); Console.WriteLine(c + d + k); }; f(); f(); Console.WriteLine($"{a} {b}"); }
}
static class C2 { public static (int, int) Two(out int v) { v = 4; return (5, 6); } }

static class Program
{
    static void Main()
    {
        var q = new Q();
        q.Go();
        Console.WriteLine(Q.Of(in q));
        { var d = new D(1, 2); Action f = () => { var (a, b) = d; Console.WriteLine(a + b); }; f(); f();
        }

        {
            var li = new List<D> { new D(1, 2) }; var (a, b) = li[0]; (a, b) = li[0]; Console.WriteLine($"{a} {b} {li[0].A}");
        }

        {
            var li = new List<D> { new D(1, 2), new D(5, 6) }; foreach (var d in li) { var (a, b) = d; Console.WriteLine($"{a} {b}"); } foreach (var d in li) { Console.WriteLine(d.A); }
        }

        {
            var ar = new D?[] { new D(1, 2) }; var (a, b) = ar[0]!; ((a, _), b) = (ar[0]!, 9); Console.WriteLine($"{a} {b} {ar[0]!.A}"); var m = new Dictionary<int, D> { [1] = new D(3, 4) }; (a, b) = m[1]; (a, b) = m[1]; Console.WriteLine($"{a} {b}"); foreach (var (k, v) in m) { ((a, _), b) = (v, k); Console.WriteLine($"{a} {b}"); }
        }

        {
            var li = new List<D> { new D(1, 2) }; Func<int> f = () => { var (a, b) = li[0]; return a; }; Console.WriteLine(f() + f()); var h = new R(1, 2); Func<int> g = () => { var ((a, _), b) = (h, 3); return a + b; }; Func<int> g2 = () => { var (a, b) = h; return a + b + h.A; }; Console.WriteLine(g() + g2() + h.B);
        }

        {
            int a; a = 7; int c; ((int d, int e), c) = (C2.Two(out a), a + 1); Console.WriteLine($"{c} {d} {e} {a}"); }
    }
}
