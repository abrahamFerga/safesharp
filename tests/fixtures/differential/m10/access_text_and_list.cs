using System;
using System.Collections.Generic;
using static H;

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
        string? s = "héllo";
        string? n = null;
        int? a = s?.Length;
        W(a!.Value);
        W(n?.Length is null);
        W(n?.Length == 0);
        W(s?.Length == 5);
        char? c = s?[1];
        W(c == 'é');
        W(n?[1] == null);
        W((s?.IndexOf('l')) ?? -1);
        W(n?.IndexOf('l') ?? -2);
        List<int>? l = [1, 2, 3];
        List<int>? m = null;
        W(l?.Count == 3);
        W(m?.Count == 3);
        W(l?[1] ?? 0);
        W(m?[1] ?? 0);
        int? e = l?[^1];
        W(e ?? 0);
        W(l?.Contains(2) == true);
        W(m?.Contains(2) == true);
        int[]? r = [4, 5];
        int[]? q = null;
        W(r?[0] + r?[1] == 9);
        W(q?[0] is null);
        W(q?.Length ?? 9);
        W(r?.Length is 2);
        List<string?>? t = ["a", null ];
        W(t?[0]);
        W(t?[1]);
        W(t?[0]?.Length ?? 5);
        W(t?[1]?.Length ?? 5);
        W(t?[1]?.Length is null);
        if (l?.Count > 2 && s?.Length < 9)
            W("both");
        while (l?.Count > 0)
        {
            l.RemoveAt(0);
            W(l.Count);
        }

        Console.WriteLine();
    }
}
