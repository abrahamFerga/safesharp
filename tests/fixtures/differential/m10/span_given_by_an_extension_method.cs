using System;
using static H;

static class X
{
    public static Span<int> Mid(this int[] a) => a.AsSpan(1, 2);
    public static ReadOnlySpan<int> Rd(this int[] a) => a.AsSpan(1, 2);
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
        int[] a = [1, 2, 3, 4];
        a.Mid()[0] = 5;
        W(a[1]);
        W(a.Rd()[0]);
        var r = a.Rd();
        W(a[0]);
        W(r[1]);
        Console.WriteLine();
    }
}
