using System;

record struct P(int X, string? S);
sealed class C { public P F; public P[] A = new P[1]; }
static class Q { public static P Set(ref P p) { p = new P(9, "z"); return p; } }

static class Program
{
    static void Main()
    {
        var p = new P(1, "a"); Console.WriteLine(p.Equals(Q.Set(ref p))); p = new P(1, "a"); Console.WriteLine(p == Q.Set(ref p)); var c = new C();
        Console.WriteLine(c.F.Equals(Q.Set(ref c.F))); Console.WriteLine(c.A[0].Equals(Q.Set(ref c.A[0]))); Console.WriteLine(new P(9, "z").Equals(Q.Set(ref p)));
    }
}
