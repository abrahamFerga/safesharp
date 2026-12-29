using System;
using static H;

sealed class C
{
    public string? T;
    public C? N;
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
        var c = new C
        {
            T = "a" + P(1)
        };
        int i = 0;
        ReadOnlySpan<char> s = "none";
        while (c.T is { Length: > 0 } o && i < 3)
        {
            ReadOnlySpan<char> u = o;
            W(u.Length);
            i++;
            c.T = i == 2 ? null : o + i;
        }

        W(s.Length);
        Console.WriteLine();
    }
}
