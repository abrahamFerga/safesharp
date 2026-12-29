using System;
using static H;

static class X
{
    public static int Sum(this ReadOnlySpan<int> s)
    {
        int t = 0;
        foreach (int x in s)
            t += x;
        return t;
    }

    public static void Neg(this Span<int> s)
    {
        foreach (ref int x in s)
            x = -x;
    }

    public static Span<int> Tail(this Span<int> s) => s.Slice(1);
    public static ReadOnlySpan<int> Rest(this ReadOnlySpan<int> s) => s.Slice(1);
    public static ReadOnlySpan<char> Skip(this ReadOnlySpan<char> s, int n) => s.Slice(n);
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
        int[] a = [1, 2, 3, 4];
        ReadOnlySpan<int> r = a;
        W(r.Sum());
        W(r.Rest().Rest().Sum());
        a.AsSpan().Tail().Neg();
        W(a[1]);
        W(a[0]);
        Span<int> s = a;
        s.Tail().Tail().Neg();
        W(s[3]);
        W("hello".AsSpan().Skip(2).ToString());
        s.Neg();
        W(s[0]);
        W(X.Sum(a));
        Console.WriteLine();
    }
}
