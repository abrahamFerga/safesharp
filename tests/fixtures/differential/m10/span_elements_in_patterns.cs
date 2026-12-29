using System;
using static H;

enum K
{
    A,
    B
}

struct Pt
{
    public int X;
    public string? N;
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
        int[] a = [1, 5, 9];
        ReadOnlySpan<int> s = a;
        W(s[0] is 1 or 2);
        W(s[1] is> 3 and var v ? v : 0);
        W(s[2] switch
        {
            < 3 => 0,
            > 8 => 2,
            _ => 1
        });
        W(s.Length is 3);
        W(s.Slice(1).Length switch
        {
            0 => "none",
            2 => "two",
            _ => "many"
        });
        Span<Pt> p = new Pt[2];
        p[0].X = 4;
        p[0].N = "n" + P(1);
        W(p[0] is { X: 4, N: var n } ? n : "no");
        W(p[1] is { N: null });
        ref Pt q = ref p[0];
        q.X = 5;
        W(p[0].X);
        Span<K> k = [K.B, K.A];
        W(k[0] is K.B);
        switch (s[1])
        {
            case 5 when s.Length > 2:
                W("five");
                break;
            default:
                W("x");
                break;
        }

        ReadOnlySpan<char> c = "abc";
        W(c[0] is >= 'a' and <= 'z');
        W(c.ToString()is "abc");
        W(c.Slice(1).ToString() switch
        {
            "bc" => 1,
            _ => 0
        });
        Console.WriteLine();
    }
}
