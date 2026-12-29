using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
    public string? T;
}

static class U
{
    public static string? C(in Nd n) => n is { T: (null or { Length: > 1 }) and var t } ? t : "no";
    public static int D(in int? [] a) => a is [(null or > 3) and var x, ..] ? x ?? -1 : -2;
    public static int E((string? , int? ) t) => t is ((null or "a") and var s, var k) ? (s?.Length ?? 5) + (k ?? 10) : -2;
    public static int F(Shared<Nd>? s) => s is (null or { Value.V: 3 }) and var q ? q?.Value.V ?? -1 : -2;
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
        Nd? o = new Nd
        {
            V = 3
        };
        if (o != null)
        {
            W(U.C(in o));
            o.T = "x";
            W(U.C(in o));
            o.T = "xy";
            W(U.C(in o));
        }

        int? [] a = [null, 1];
        W(U.D(in a));
        a[0] = 4;
        W(U.D(in a));
        a[0] = 2;
        W(U.D(in a));
        W(U.E((null, null)));
        W(U.E(("a", 1)));
        W(U.E(("b", 1)));
        W(U.F(null));
        W(U.F(new Shared<Nd>(new Nd { V = 3 })));
        W(U.F(new Shared<Nd>(new Nd { V = 4 })));
        Console.WriteLine();
    }
}
