using System;
using static H;

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        int[] a = [1, 2, 3];
        Span<int> s = a;
        (s[0], s[2]) = (s[2], s[0]);
        (int x, int y) = (s[0], s[1]);
        W(x * 10 + y);
        var t = (s[1], N: s.Length);
        W(t.N);
        W((s[0], s[1])is (3, > 1));
        W((s.Length, s[2]) switch
        {
            (3, var z) => z,
            _ => 0
        });
        Console.WriteLine();
    }
}
