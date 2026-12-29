using System;
using static H;

sealed class C
{
    public string? T;
    public string S = "s";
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
        C? c = new C
        {
            T = "a" + P(1)
        };
        ReadOnlySpan<char> s = c?.T;
        c = null;
        W(s.Length);
        ReadOnlySpan<char> z;
        {
            string q = "q" + P(2);
            z = q ?? "k";
        }

        W(z.Length);
        Console.WriteLine();
    }
}
