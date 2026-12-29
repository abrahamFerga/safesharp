using System;
using static H;

sealed class Nn
{
    public string? T;
    public Nn? L;
    public string S = "sss";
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
        string? t = null;
        ReadOnlySpan<char> s = t ?? "dflt";
        W(s.Length);
        t = "x" + P(1);
        s = (t ?? "y").AsSpan();
        W(s.ToString());
        Nn? n = new Nn
        {
            T = "ab" + P(2)
        };
        W(n?.T?.AsSpan().Length ?? 0);
        W(n?.S.AsSpan(1).ToString());
        W(n?.L?.S.AsSpan().Length ?? -1);
        ReadOnlySpan<char> z = n?.T ?? "none";
        W(z.ToString());
        W((n?.T ?? "q").AsSpan(1).Length);
        if (n is { T: { } u })
        {
            ReadOnlySpan<char> w = u;
            W(w[0] == 'a');
        }

        t ??= "k";
        W(t.AsSpan().IndexOf('1'));
        Console.WriteLine();
    }
}
