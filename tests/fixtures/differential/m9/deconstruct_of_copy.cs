using System;
using System.Collections.Generic;

struct S { public int A; public string? N; public S(int a) { A = a; N = "n" + a; } public void Deconstruct(out int x, out string? y) { x = A; y = N; A = 100; N = "changed"; } }
struct Holder { public int[]? Items; public int K; public readonly void Deconstruct(out int x, out int y) { x = K; y = Items!.Length; Items![0]++; } }
sealed class C { public S F = new S(1); public S[] A = { new S(2) }; public List<S> L = new List<S> { new S(3) }; public S P { get; set; } = new S(4); }
sealed class D { public int A; public int[]? N; public void Deconstruct(out int x, out int y) { x = A; y = ++A; N = new int[A]; } }
static class Q
{
    public static int In(in S s) { var (a, b) = s; return a + s.A; }
    public static int Ref(ref S s) { var (a, b) = s; return a + s.A; }
}

static class Program
{
    static void Main()
    {
        var c = new C(); var (a, b) = c.F; var ((d, e), (f, g)) = (c.A[0], c.L[0]); var (h, i) = c.P;
        Console.WriteLine($"{a}{b} {d}{e} {f}{g} {h}{i}"); Console.WriteLine($"{c.F.A} {c.F.N} {c.A[0].N} {c.L[0].N} {c.P.N} {Q.In(in c.F)} {Q.Ref(ref c.F)}");
        foreach (var x in c.A) { var (k, l) = x; Console.WriteLine($"{k}{l}{x.A}"); }
        var o = new D(); var ((m, n), (p, q), r) = (o, o, o.A); Console.WriteLine($"{m}{n}{p}{q}{r}{o.N!.Length}");
        var s = new Holder { Items = new int[3], K = 2 }; var (t, u) = s; var ((v, w), z) = (s, 5); Console.WriteLine($"{t}{u}{v}{w}{z}{s.Items![0]}");
    }
}
