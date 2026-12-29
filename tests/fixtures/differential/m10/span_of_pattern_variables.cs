using System;
using static H;

sealed class C
{
    public int[]? A;
    public string? T;
    public int K;
}

union U(C, int);
static class X
{
    public static int F(in C c) => c.A is { } o ? o.AsSpan().Length : -1;
    public static int G(in C c) => c switch
    {
        { A: { Length: > 1 }, K: var k } => k,
        { T: { } t } => t.AsSpan(1).Length + 10,
        _ => 0
    };
    public static ReadOnlySpan<int> H(in C c)
    {
        if (c.A is { } o)
            return o;
        return default;
    }

    public static int J(U u) => u is C c && c.A is { } a ? a.AsSpan(1).Length : 5;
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
        var c = new C
        {
            A = [1, 2, 3],
            T = "abc" + P(1),
            K = 4
        };
        W(X.F(in c));
        W(X.G(in c));
        c.A = null;
        W(X.F(in c));
        W(X.G(in c));
        c.A = [6];
        W(X.H(in c)[0]);
        if (c.A is { } q)
        {
            Span<int> s = q;
            s[0] = 3;
        }

        W(c.A[0]);
        W(X.J(3));
        W(X.J(c));
        Console.WriteLine();
    }
}
