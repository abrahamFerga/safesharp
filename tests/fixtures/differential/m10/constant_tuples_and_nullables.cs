using System;
using static H;

readonly record struct R(int X, int? Y);
static class U
{
    public static readonly (int A, string B) T = (1, "b");
    public static readonly int? N = 3;
    public static readonly int? M = null;
    public static readonly R Rr = new(2, null);
    static readonly (int, int)? O = (4, 5);
    public static int G() => O is (4, var y) ? y : 0;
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
        W(U.T.A);
        W(U.T.B);
        W(U.N ?? 0);
        W(U.M is null);
        W(U.Rr.Y ?? 7);
        W(U.G());
        W(U.T is (1, "b"));
        var(a, b) = U.T;
        W(a);
        W(b);
        W($"{U.N}{U.M}{U.Rr.X}");
        Console.WriteLine();
    }
}
