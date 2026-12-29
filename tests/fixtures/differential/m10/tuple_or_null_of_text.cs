using System;
using static H;

static class U
{
    public static string? N(int v) => v == 0 ? null : "n" + v;
    public static (int, string? )? A(in string? s, string? t) => t?.Length > 1 ? (P(1), s ?? t) : null;
    public static (long, string? )? B(int v) => (v, N(v));
    public static (int, string? )? C(int v) => v switch
    {
        0 => null,
        1 => (v, N(0)),
        _ => (v, "x")};
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        string? s = null;
        W(U.A(in s, "ab")?.Item2);
        W(U.A(in s, "a")is null);
        W(U.B(0)?.Item2 ?? "nn");
        W(U.B(2)?.Item1 is 2);
        W(U.C(0)is null);
        W(U.C(1)?.Item2 ?? "none");
        W(U.C(2)?.Item2);
        (int, string? )? m = null;
        m = P(2) == 2 ? (3, s) : null;
        W(m is (3, null));
        (int, (string? , int? )? )? k = (1, (s, 4));
        W(k is (1, (null, 4)));
        Console.WriteLine();
    }
}
