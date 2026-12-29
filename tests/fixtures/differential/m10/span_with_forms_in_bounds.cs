using System;
using static H;

sealed class C
{
    public int? K;
    public string? T;
    public int[]? A;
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
        int[] a = [1, 2, 3, 4, 5];
        C? c = new C
        {
            K = 2,
            T = "ab" + P(1)
        };
        W(a.AsSpan(c?.K ?? 0).Length);
        W(a.AsSpan(P(1) switch
        {
            1 => 1,
            _ => 0
        }, c.T is { Length: var n } ? n : 1).Length);
        W("hello".AsSpan(c.T?.Length ?? 0).ToString());
        W(c.T.AsSpan(c.K is { } k ? k : 0).ToString());
        W((P(2) > 1 ? c.T ?? "z" : "yy").AsSpan(1).ToString());
        ReadOnlySpan<char> s = P(1) > 5 ? c.T ?? "z" : c?.T ?? "yy";
        W(s.ToString());
        s = P(1) == 1 ? "q" + P(3) : c.T;
        W(s.ToString());
        W(a.AsSpan()[c.K ?? 0]);
        a.AsSpan()[c.K is 2 ? 1 : 0] = c.T is { } t ? t.Length : 0;
        W(a[1]);
        Console.WriteLine();
    }
}
