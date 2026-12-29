using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<string> G()
    {
        yield return "1";
        yield return "x";
        yield return "3";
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
        int sum = 0;
        foreach (string s in U.G())
        {
            if (!int.TryParse(s, out int v))
            {
                W("bad");
                continue;
            }

            sum += v;
            if (s is ['3', ..] and var t)
            {
                W(t);
            }

            bool big = v is> 2 and var w && w < 9;
            W(big ? 1 : 0);
        }

        W(sum);
        Console.WriteLine();
    }
}
