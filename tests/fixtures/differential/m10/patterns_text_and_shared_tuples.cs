using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
}

readonly record struct Ri(int A, string? S);
static class U
{
    public static (int, string) A((int, string) t) => t is var x ? x : (0, "");
    public static int B((int, Shared<Nd>) t) => t is (_, { Value.V: > 1 } s) ? s.Value.V : 0;
    public static (int, Shared<Nd>) C((int A, Shared<Nd> S) t) => t switch
    {
        { A: 1 } x => x,
        var y => (y.A * 2, y.S)};
    public static string D((int, string) t) => t is (> 0, var s) ? s : "neg";
    public static int E((string, Shared<Nd>? )? t) => t is { } x ? x.Item2?.Value.V ?? -1 : -2;
    public static int F(int n, Shared<Nd> s)
    {
        int r = 0;
        for (int i = 0; i < n; i++)
        {
            if (s is { Value.V: 7 } q)
                r += q.Value.V;
            if (s is var z && i == 1)
                continue;
            r++;
        }

        return r;
    }
}

static class H
{
    public static int P(int v)
    {
        Console.Write("P" + v + " ");
        return v;
    }

    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        var s = new Shared<Nd>(new Nd { V = 7 });
        W(U.A((1, "a")).Item2);
        W(U.B((1, s)));
        W(U.C((1, s)).Item2 == s);
        W(U.C((4, s)).Item1);
        W(U.D((1, "d" + P(2))));
        W(U.D((-1, "e")));
        W(U.E(("k", s)));
        W(U.E(("k", null)));
        W(U.E(null));
        W(U.F(3, s));
        Console.WriteLine();
    }
}
