using System;
using static H;

static class X
{
    public static int D(ReadOnlySpan<int> s = default, int k = 3) => s.Length + k;
    public static int O(int a, ReadOnlySpan<int> s, int b) => a * 100 + s[0] * 10 + b;
    public static int[] M(int n) => new int[]
    {
        P(n),
        1
    };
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
        int[] a = [4];
        W(X.D());
        W(X.D(a));
        W(X.D(k: 1));
        W(X.O(b: P(1), s: a, a: P(2)));
        W(X.O(b: P(1), s: X.M(3), a: P(2)));
        Console.WriteLine();
    }
}
