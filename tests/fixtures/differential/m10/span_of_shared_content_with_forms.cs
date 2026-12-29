using System;
using SafeSharp;
using static H;

sealed class C
{
    public int[] A = [1, 2];
    public string? T;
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
        Shared<C>? c = new Shared<C>(new C { T = "t" + P(1) });
        W(c?.Value.A.AsSpan(1).Length ?? 0);
        W(c is { Value.T: { } t } ? t.AsSpan(1).Length : 0);
        ReadOnlySpan<int> s = c.Value.A;
        W(s[1]);
        if (c.Value.T is { } q)
        {
            ReadOnlySpan<char> u = q;
            c = null;
            W(u.ToString());
        }

        c ??= new Shared<C>(new C());
        ReadOnlySpan<int> s2 = c.Value.A;
        W(s2[0]);
        Console.WriteLine();
    }
}
