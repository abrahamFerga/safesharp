using System;
using static H;

struct S1
{
    public int A;
    public string? T;
    public readonly int Twice() => A * 2;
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
        int? n = 5;
        int? m = null;
        W(n?.ToString());
        W(m?.ToString());
        W(n?.CompareTo(3) ?? 9);
        (int A, string B)? t = (3, "x");
        W(t?.B);
        W(t?.A ?? 0);
        t = null;
        W(t?.B);
        W(t?.A ?? 7);
        bool? b = true;
        W(b?.ToString());
        char? c = 'x';
        W(c?.ToString());
        double? d = 1.5;
        W(d?.ToString());
        Console.WriteLine();
    }
}
