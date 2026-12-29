using System;
using static H;

struct P6
{
    public double X;
    public float Y;
    public double? Z;
}

static class U
{
    public static int A(double d) => d switch
    {
        < 0 => 1,
        >= 0 and < 1.5 => 2,
        >= 1.5 => 3,
        _ => 4
    };
    public static bool B(double d) => d is> 1;
    public static bool C(double d) => d is not > 1;
    public static bool D(double d) => d is not (> 1 or <= 1);
    public static int E(float f)
    {
        switch (f)
        {
            case> 1.5f:
                return 1;
            case <= 1.5f and var x when x > 0:
                return 2;
            case var y when y != y:
                return 3;
            default:
                return 4;
        }
    }

    public static int F(double? d) => d switch
    {
        null => 0,
        > 2.5 => 1,
        <= 2.5 => 2,
        { } v => v != v ? 3 : 4
    };
    public static double G(double? d) => d is> 1 and var x ? x : -1;
    public static int H(P6 p) => p is { X: > 1, Y: < 2 } ? 1 : p is { Z: >= 3 } ? 2 : p is { Z: null } ? 3 : 4;
    public static bool I((double, int? ) t) => t is (> 0.5, null);
    public static double J(double d) => d is var v ? v : 0;
    public static bool K(double[] a) => a is [> 1, .., < 0];
    public static bool L(double? d) => d is not <= 0;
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
        double[] v = [-1, -0.0, 0, 1, 1.5, 2, double.NaN, double.PositiveInfinity, double.NegativeInfinity];
        foreach (double d in v)
        {
            W(U.A(d));
            W(U.B(d));
            W(U.C(d));
            W(U.D(d));
            W(U.E((float)d));
            W(U.F(d));
            W(U.G(d) > 1);
            W(U.L(d));
            W(U.I((d, null)));
            W(U.J(d) == d);
        }

        W(U.F(null));
        W(U.L(null));
        W(U.H(new P6 { X = 2, Y = 1 }));
        W(U.H(new P6 { Z = 3 }));
        W(U.H(new P6()));
        W(U.H(new P6 { Z = double.NaN }));
        W(U.K([2, 5, -1]));
        W(U.K([2]));
        Console.WriteLine();
    }
}
