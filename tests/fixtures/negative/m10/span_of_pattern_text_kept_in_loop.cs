using System;
using static H;

sealed class C
{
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
        var c = new C
        {
            T = "a" + P(1)
        };
        ReadOnlySpan<char> s = "none";
        for (int i = 0; i < 2; i++)
        {
            if (c.T is { } o)
            {
                W(s.Length);
                s = o;
                c.T = "bb" + P(i);
            }
        }

        W(s.Length);
        Console.WriteLine();
    }
}
