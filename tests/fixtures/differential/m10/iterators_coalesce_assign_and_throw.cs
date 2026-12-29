using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<string?> G()
    {
        string? k = null;
        k ??= "first";
        yield return k;
        k = null;
        yield return k;
        int? c = null;
        c ??= 4;
        yield return "c" + c;
    }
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
        string? last = null;
        int? n = null;
        foreach (string? s in U.G())
        {
            last ??= s;
            n ??= s?.Length;
            W(last ?? "-");
            W(n ?? 0);
            string z = s ?? "gone";
            W(z);
        }

        W(last ?? "");
        Console.WriteLine();
    }
}
