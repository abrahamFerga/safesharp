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
        List<int?> a = [1, null ];
        List<int?> b = [..a, 3];
        W(b.Count);
        Console.WriteLine();
    }
}
