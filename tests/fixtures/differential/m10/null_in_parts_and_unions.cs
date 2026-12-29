using System;
using static H;

sealed class Nd
{
    public int V;
}

union Un(Nd, int);
static class U
{
    public static Nd? Mk(int v) => v == 0 ? null : new Nd
    {
        V = v
    };
    public static (Nd? , int) T(int v) => (Mk(v), v);
    public static string F(in Un u) => u switch
    {
        Nd n => "o" + n.V,
        int i => "i" + i
    };
    public static bool H(in Un u) => u is Nd or int;
    public static string? S(string? s) => s is var t ? t : "x";
    public static int? N(int? s) => s is var t ? t : 3;
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
}

static class H
{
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
        var(p, q) = U.T(0);
        W(p?.V ?? -1);
        (var r, _) = U.T(5);
        W(r?.V ?? -1);
        W(p is var pp && pp == null);
        foreach (var x in new Nd? [2])
            W(x?.V ?? -3);
        Un u = new Nd
        {
            V = 4
        };
        W(U.F(in u));
        W(U.H(in u));
        u = 3;
        W(U.F(in u));
        W(U.S(null));
        W(U.N(null) ?? 8);
        Console.WriteLine();
    }
}
