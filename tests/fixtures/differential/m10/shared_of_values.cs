using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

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
        Shared<string>? t = new Shared<string>("te" + P(1));
        W(t?.Value);
        W(t?.Value.Length ?? 0);
        W(t is { Value: "te1" });
        W(t is { Value: var x } ? x : "no");
        Shared<int?> q = new Shared<int?>(null);
        W((q?.Value ?? 5));
        W(q is { Value: null });
        W(new Shared<(int A, string? B)>((1, null)).Value is (1, null));
        Shared<List<int>>? l = new Shared<List<int>>([1, 2]);
        W(l?.Value.Count ?? 0);
        W(l?.Value[^1] ?? 0);
        W(l is { Value.Count: 2 });
        Shared<int[]> a = new Shared<int[]>([4, 5]);
        W(a.Value is [4, var z] ? z : 0);
        W(a is { Value: [_, 5] });
        Console.WriteLine();
    }
}
