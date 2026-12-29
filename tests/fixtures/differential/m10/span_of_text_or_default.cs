using System;
using static H;

static class X
{
    public static ReadOnlySpan<char> F(in string? a) => a is null ? "nul" : a;
    public static ReadOnlySpan<char> Trim(ReadOnlySpan<char> s)
    {
        while (s.Length > 0 && s[0] is ' ' or '\t')
            s = s.Slice(1);
        return s;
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
        string? z = null;
        W(X.F(in z).ToString());
        z = "zz" + P(1);
        W(X.F(in z).ToString());
        W(X.Trim(" \t x y").ToString());
        W(X.Trim(z ?? "").Length);
        W(X.Trim("  ").IsEmpty);
        Console.WriteLine();
    }
}
