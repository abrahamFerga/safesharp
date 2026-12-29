using System;
using static H;

static class U
{
    public static int A(int? x) => x is int and var p ? p : 0;
    public static int B(int? x) => x switch
    {
        > 0 and var p => p,
        _ => 0
    };
    public static int C(int? x) => x is { } and var q ? q : -1;
    public static int D((int, int? ) t) => t is (_, > 1 and var p) ? p : -2;
    public static int? E(int? x) => x is var p and > 3 ? p : -3;
    public static int? F(int? x) => x is (null or > 3) and var p ? p : 9;
    public static int G(int? x) => x is not null and (> 2 and < 9) and var p ? p : 8;
    public static bool H(int? x) => x is int and not 3;
    public static int I(int? x)
    {
        switch (x)
        {
            case> 5 and var a when a % 2 == 0:
                return a;
            case not null and var b:
                return -(b ?? 0);
            default:
                return 100;
        }
    }

    public static int J((int A, int B)? t) => t is { } and (var a, > 1) ? a : 7;
    public static string K(string? s) => s is not null and var t ? t : "?";
    public static string L(string? s) => s is { Length: > 1 } and var t and not "ab" ? t : "!";
    public static int M((int? A, int) t) => t is { A: > 1 and var a } ? a : 6;
    public static int N(char? c) => c is >= 'a' and <= 'z' and var d ? d - 'a' : -1;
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

    public static N M(int v)
    {
        Console.Write("M" + v + " ");
        return new N
        {
            V = v,
            S = "s" + v
        };
    }
}

static class Program
{
    static void Main()
    {
        W(U.A(4));
        W(U.A(null));
        W(U.B(5));
        W(U.B(null));
        W(U.B(-1));
        W(U.C(0));
        W(U.C(null));
        W(U.D((1, 2)));
        W(U.D((1, null)));
        W(U.D((1, 1)));
        W(U.E(4) ?? -9);
        W(U.E(null) ?? -9);
        W(U.F(null) ?? -9);
        W(U.F(4) ?? -9);
        W(U.F(1) ?? -9);
        W(U.G(3));
        W(U.G(null));
        W(U.G(9));
        W(U.H(null));
        W(U.H(3));
        W(U.H(4));
        W(U.I(8));
        W(U.I(7));
        W(U.I(null));
        W(U.J((5, 2)));
        W(U.J(null));
        W(U.J((5, 1)));
        W(U.K(null));
        W(U.K("k"));
        W(U.L("ab"));
        W(U.L("abc"));
        W(U.L(null));
        W(U.M((3, 1)));
        W(U.M((null, 1)));
        W(U.N('c'));
        W(U.N(null));
        Console.WriteLine();
    }
}
