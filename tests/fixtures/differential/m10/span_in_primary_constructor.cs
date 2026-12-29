using System;
using static H;

sealed class C(ReadOnlySpan<int> s, string t)
{
    public readonly int N = s.Length;
    public readonly int[] Copy = s.ToArray();
    public string T => t;
}

readonly struct R(Span<int> s)
{
    public readonly int F = s[0];
}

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
        int[] a = [4, 5];
        var c = new C(a, "t");
        W(c.N);
        W(c.Copy[1]);
        W(c.T);
        W(new R(a.AsSpan(1)).F);
        Console.WriteLine();
    }
}
