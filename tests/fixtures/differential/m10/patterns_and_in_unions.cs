using System;
using static H;

union Nu(int, Tx, Sq5, double, char);
struct Tx
{
    public string? T;
    public int K;
}

sealed class Sq5
{
    public int S;
}

interface I5
{
}

sealed class A5 : I5
{
    public int X;
}

static class U
{
    public static int A(Nu u) => u switch
    {
        int and > 3 => 1,
        int and var p => p * 10,
        Tx and { T: "x" } => 2,
        Tx and var s => (s.T?.Length ?? 0) + 50,
        Sq5 { S: > 1 } => 4,
        double and > 1 => 7,
        double and not (> 1 or <= 1) => 8,
        char and (>= 'a' and <= 'z' or '_') and var c => c,
        _ => 5
    };
    public static bool B(Nu u) => u is int and > 3;
    public static bool C(Nu u) => u is not (int and < 3);
    public static bool D(Nu u) => u is (int and 5) or Tx;
    public static int E(I5 i) => i is A5 and { X: > 2 } ? 1 : 0;
    public static string? F(Nu u) => u is Tx and var s ? s.T : "no";
    public static int G(Nu u)
    {
        switch (u)
        {
            case int and > 7:
                return 1;
            case int and 7:
                return 2;
            case int i:
                return i;
            case double and var d when d > 0:
                return 3;
            default:
                return 4;
        }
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
        W(U.A(5));
        W(U.B(5));
        W(U.C(5));
        W(U.D(5));
        W(U.A(2));
        W(U.B(2));
        W(U.C(2));
        W(U.D(2));
        W(U.A(new Tx { T = "x" }));
        W(U.C(new Tx()));
        W(U.D(new Tx()));
        W(U.A(new Tx { T = "abc" }));
        W(U.F(new Tx { T = "q" + P(1) }));
        W(U.F(3));
        W(U.A(new Sq5 { S = 2 }));
        W(U.B(new Sq5()));
        W(U.A(new Sq5()));
        W(U.A(2.5));
        W(U.A(double.NaN));
        W(U.A(0.5));
        W(U.A('c'));
        W(U.A('_'));
        W(U.A('C'));
        W(U.E(new A5 { X = 3 }));
        W(U.G(8));
        W(U.G(7));
        W(U.G(6));
        W(U.G(0.5));
        W(U.G('c'));
        Console.WriteLine();
    }
}
